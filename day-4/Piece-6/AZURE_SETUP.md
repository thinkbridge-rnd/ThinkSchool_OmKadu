# Piece-6: Application Insights + Key Vault runbook

The code is already done (`QuotesApi/Program.cs`). This file is the part that happens in Azure.
Nothing here has been run against a real subscription yet. Commands marked **(verify)** are from
memory of the Azure CLI and should be checked with `--help` the first time.

## How the code behaves

| Setting | Result |
|---|---|
| Nothing configured (default) | Runs exactly as before: Serilog console, OTLP to local Jaeger. |
| `ApplicationInsights:ConnectionString` present | Traces, metrics and logs go to Application Insights (OTLP exporter is skipped). |
| `KeyVault:Uri` present | The connection string is read from the vault secret `ApplicationInsights--ConnectionString`. |
| `KeyVault:Uri` present but unreachable | App refuses to start (fatal error in the log). Deliberate. |

No connection string is stored in the repo. Only the vault address is configuration.

## 1. Create the resources

Pick your own names (vault names must be globally unique) and region.

```powershell
az login
az account set --subscription "<subscription name or id>"

$rg   = "rg-quotes"
$loc  = "centralindia"
$law  = "log-quotes"
$appi = "appi-quotes"
$kv   = "kv-quotes-<unique-suffix>"

az group create -n $rg -l $loc

# Application Insights stores its data in a Log Analytics workspace (workspace-based mode)
az monitor log-analytics workspace create -g $rg -n $law -l $loc
az monitor app-insights component create --app $appi -g $rg -l $loc --workspace $law   # (verify: may offer to install an extension)

# Key Vault using role-based access (no access policies)
az keyvault create -n $kv -g $rg -l $loc --enable-rbac-authorization true
```

## 2. Put the connection string in the vault

```powershell
$cs = az monitor app-insights component show --app $appi -g $rg --query connectionString -o tsv
$kvId = az keyvault show -n $kv -g $rg --query id -o tsv
$me = az ad signed-in-user show --query id -o tsv

# You need permission to write secrets
az role assignment create --role "Key Vault Secrets Officer" --assignee $me --scope $kvId

# Double dash = colon in .NET configuration: ApplicationInsights:ConnectionString
az keyvault secret set --vault-name $kv --name "ApplicationInsights--ConnectionString" --value $cs
```

Role assignments can take a minute or two to apply.

## 3. Let the app read the vault

- **On your PC:** needs the role "Key Vault Secrets User" on the vault, and `az login`.
  `DefaultAzureCredential` uses your Azure CLI login. Store the vault address in user secrets (never committed):

  ```powershell
  cd day-4\Piece-6\QuotesApi
  dotnet user-secrets set "KeyVault:Uri" "https://<your-vault-name>.vault.azure.net/"
  ```

- **In Azure (App Service, Container Apps, ...):** turn on the app's **managed identity**, give that identity
  the "Key Vault Secrets User" role on the vault, and set the app setting `KeyVault__Uri`.
  No passwords or keys are involved.

## 4. Check data arrives

Run the API, send a few requests (register, login, POST a quote), then in the portal open
**Application Insights, Logs**. Data usually appears within 2 to 5 minutes.

## 5. Useful KQL

Logs for one user (the `{UserId}` in log messages becomes a searchable field):

```kusto
traces
| where timestamp > ago(15m)
| where customDimensions.UserId == "<user id>"
| order by timestamp asc
```

Everything that happened in ONE request (the id is the same one printed as `[TraceId]` in the console):

```kusto
union requests, dependencies, traces, exceptions
| where operation_Id == "<trace id from the console log line>"
| order by timestamp asc
| project timestamp, itemType, name, message, duration, success
```

Slowest quote creations (note the request name ends in a slash: `POST /api/quotes/`):

```kusto
requests
| where timestamp > ago(1h)
| where name startswith "POST /api/quotes"
| summarize avg(duration), percentiles(duration, 50, 95, 99), count() by bin(timestamp, 5m)
| order by timestamp desc
```

Failed logins (security signal; no emails are logged):

```kusto
traces
| where timestamp > ago(1h) and message startswith "Login failed"
| summarize attempts = count() by bin(timestamp, 5m)
```

## 6. The alert: slow POST /api/quotes

Goal: email only when it needs action. Average response time above 500 ms over 5 minutes,
and only when there was enough traffic to mean something (a single slow request is noise).

**Alert query (log search alert):**

```kusto
requests
| where timestamp > ago(5m)
| where name startswith "POST /api/quotes"
| summarize AvgMs = avg(duration), Requests = count()
| where Requests >= 5 and AvgMs > 500
```

Portal steps (the reliable route):

1. Application Insights, **Alerts**, **Create**, **Alert rule**.
2. Condition: **Custom log search**, paste the query above.
   - Measure: **Table rows**, aggregation **Count**, operator **Greater than 0**.
   - Evaluate every **5 minutes**, lookback **5 minutes**.
3. Actions: create an **action group** with an **Email** notification to your address.
4. Name it `quotes-post-slow`, severity 2 (Warning), and save.

To test it: temporarily lower the threshold to `AvgMs > 1` and send 5 or more POSTs, then put it back.

Everything else (error counts, p95 latency charts, failed logins) belongs on a dashboard, not in an alert.

## Cost note

Application Insights is billed per GB ingested (a monthly free allowance exists, check current terms).
This app is tiny. The Key Vault and the alert rule cost very little. When you finish learning, delete
everything with `az group delete -n rg-quotes`.
