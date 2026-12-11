# Command for resource group creation
```powershell
az group create -n thinkschool-rg -l centralindia
```

# Command for creating environment:
```powershell
az containerapp env create -n thinkschool-env -g thinkschool-rg -l
```

# Deploy QuotesApi to Azure Container Apps using Azure Developer CLI (azd)

## 1. Overview

In this task, we deployed the **QuotesApi .NET application** to **Azure Container Apps** using the Azure Developer CLI (`azd`).

The deployment involved:

1. Preparing the Azure environment.
2. Initializing the project for `azd`.
3. Generating and configuring Infrastructure as Code (Bicep) files.
4. Creating the required Azure resources.
5. Connecting the application to Azure SQL Database.
6. Configuring application secrets and environment variables.
7. Building and deploying the application.
8. Checking the deployed API.

---

## 2. Install Azure Developer CLI

Azure Developer CLI (`azd`) helps manage application deployment to Azure. It can provision cloud resources, build the application, and deploy it.

On Windows, install it using:

```powershell
winget install microsoft.azd
```

Check that it is installed:

```powershell
azd version
```

Sign in to Azure:

```powershell
az login
azd auth login
```

---

## 3. Initialize the project

Move to the QuotesApi project directory:

```powershell
cd path\to\QuotesApi
```

Initialize Azure Developer CLI:

```powershell
azd init
```

Select **Use code in the current directory** and confirm the project setup.

This creates an `azure.yaml` file. It tells `azd` which application to deploy and which Azure hosting service to use.

Our `azure.yaml` configuration:

```yaml
name: quotes-api

metadata:
  template: azd-init@1.40.2

services:
  quotes-api:
    project: .
    host: containerapp
    language: dotnet

resources:
  quotes-api:
    type: host.containerapp
    port: 8080
```

Important details:

- `project: .` points to the current project directory.
- `host: containerapp` selects Azure Container Apps.
- `language: dotnet` identifies the application as a .NET application.
- `port: 8080` is the port used by the application inside the container.

---

## 4. Generate infrastructure files

Run:

```powershell
azd infra gen
```

This generates the infrastructure configuration, including:

```text
infra/
├── main.bicep
├── main.parameters.json
├── resources.bicep
├── abbreviations.json
└── modules/
```

### What is Bicep?

Bicep is an Infrastructure as Code (IaC) language used to define Azure resources in code.

Instead of manually creating every resource in the Azure Portal, we describe the required infrastructure in Bicep files and deploy it.

- `main.bicep`: Main infrastructure definition.
- `resources.bicep`: Defines the application and related Azure resources.
- `main.parameters.json`: Supplies values used by the Bicep templates.
- `abbreviations.json`: Provides naming abbreviations used when generating resource names.

### Reuse the existing Azure environment

We had already created the resource group and Container Apps environment in the earlier task. We configured the Bicep files to reuse those resources instead of creating duplicate ones.

The existing Container Apps environment was:

```text
thinkschool-env
```

The existing resource group was:

```text
thinkschool-rg
```

The existing Log Analytics workspace was also reused.

An existing resource in Bicep is referenced using the `existing` keyword. For example:

```bicep
resource containerAppsEnvironment
  'Microsoft.App/managedEnvironments@2024-03-01' existing = {
    name: containerAppsEnvironmentName
}
```

This references an existing Azure resource; it does not create a new one.

---

## 5. Configure the azd environment

Create a named environment:

```powershell
azd env new quotes-api-dev
```

Set the Azure location:

```powershell
azd env set-value AZURE_LOCATION centralindia
```

Set the resource group:

```powershell
azd env set-value AZURE_RESOURCE_GROUP thinkschool-rg
```

View the configured environment values:

```powershell
azd env get-values
```

These values tell `azd` which deployment environment, Azure region, and resource group to use.

---

## 6. Validate the Bicep template

Before provisioning, validate the main Bicep file:

```powershell
az bicep build --file .\infra\main.bicep
```

This checks and compiles the Bicep template.

We also previewed the infrastructure deployment:

```powershell
azd provision --preview
```

The preview helps identify which resources will be created and which existing resources will be reused.

---

## 7. Provision Azure infrastructure

Run:

```powershell
azd provision
```

Provisioning creates the Azure resources defined in the infrastructure templates.

For this deployment, the resources included:

- Azure Container App: `quotes-api`
- Azure Container Registry (ACR): stores the application's Docker image.
- Application Insights: collects application monitoring and telemetry data.
- Existing Container Apps environment: `thinkschool-env`
- Existing Log Analytics workspace.

### What is Azure Container Registry?

Azure Container Registry is a private registry for storing container images. The application image is built and pushed to ACR before it is deployed to Azure Container Apps.

### What is Application Insights?

Application Insights helps monitor an application by collecting telemetry such as requests, dependencies, exceptions, and performance information.

---

## 8. Create and configure Azure SQL Database

The API uses Azure SQL Database as its database.

The database connection string is provided through application configuration. It should not be hardcoded in the source code.

The connection string setting used by the application is:

```text
ConnectionStrings:DefaultConnection
```

For environment variables, .NET uses double underscores to represent configuration hierarchy:

```text
ConnectionStrings__DefaultConnection
```

For example, the environment variable can be set in PowerShell for local commands:

```powershell
$env:ConnectionStrings__DefaultConnection = "<your-connection-string>"
```

The database migrations were applied using:

```powershell
dotnet ef database update
```

This ensures that the database schema matches the EF Core migrations in the project.

### Allow the application to access the database

Azure SQL firewall rules control which client IP addresses can connect to the SQL Server.

The outbound IP address used by the deployed application must be allowed by the SQL Server firewall.

A firewall rule can be created with:

```powershell
az sql server firewall-rule create `
  --resource-group thinkschool-rg `
  --server <sql-server-name> `
  --name <rule-name> `
  --start-ip-address <ip-address> `
  --end-ip-address <ip-address>
```

Only allow the required IP addresses rather than opening database access unnecessarily.

---

## 9. Configure secrets in Azure Container Apps

Sensitive values such as the database connection string and JWT signing key should be stored as Container Apps secrets, not committed to Git.

We created two secrets:

- `sql-conn`: Azure SQL connection string.
- `jwt-signing-key`: JWT signing key.

The command structure is:

```powershell
az containerapp secret set `
  --name quotes-api `
  --resource-group thinkschool-rg `
  --secrets `
  "sql-conn=<connection-string>" `
  "jwt-signing-key=<signing-key>"
```

The actual values should be supplied securely and must not be committed to the repository.

### Reference secrets through environment variables

The application reads configuration using environment variables. We connected the environment variables to the Container Apps secrets:

```powershell
az containerapp update `
  --name quotes-api `
  --resource-group thinkschool-rg `
  --set-env-vars `
  "ConnectionStrings__DefaultConnection=secretref:sql-conn" `
  "Jwt__SigningKey=secretref:jwt-signing-key"
```

Here:

- `secretref:sql-conn` tells Container Apps to read the value from the `sql-conn` secret.
- `secretref:jwt-signing-key` tells it to read the JWT signing key from the corresponding secret.
- `ConnectionStrings__DefaultConnection` maps to `.NET` configuration key `ConnectionStrings:DefaultConnection`.
- `Jwt__SigningKey` maps to `.NET` configuration key `Jwt:SigningKey`.

---

## 10. Deploy the application

After provisioning and configuring the infrastructure, deploy the application:

```powershell
azd deploy
```

This command builds the application container image, pushes the image to Azure Container Registry, and deploys the image to Azure Container Apps.

The deployed application is hosted by the Container App.

### `azd up` vs `azd deploy`

| Command | Purpose |
|---|---|
| `azd provision` | Creates or updates the Azure infrastructure. |
| `azd deploy` | Builds and deploys the application to the existing infrastructure. |
| `azd up` | Runs provisioning and deployment together. |

In simple words:

- Use `azd up` when you want to provision the infrastructure and deploy the application as one workflow.
- Use `azd provision` when you want to create or update Azure resources separately.
- Use `azd deploy` when the infrastructure already exists and you only want to deploy the application.

We ran provisioning and deployment as separate steps so that we could configure the Azure SQL connection and Container Apps secrets between those steps.

---

## 11. Verify the deployment

Check the Container App:

```powershell
az containerapp show `
  --name quotes-api `
  --resource-group thinkschool-rg `
  --output table
```

View application logs:

```powershell
az containerapp logs show `
  --name quotes-api `
  --resource-group thinkschool-rg `
  --type console `
  --tail 50
```

The deployed API URL was:

```text
https://quotes-api.ambitiousgrass-9e579a9f.centralindia.azurecontainerapps.io
```

Test the health endpoint:

```powershell
curl.exe -i `
  "https://quotes-api.ambitiousgrass-9e579a9f.centralindia.azurecontainerapps.io/health"
```

A successful health check returns HTTP `200 OK` and a healthy status response.

---

## 12. Deployment flow — quick revision

```text
Install Azure Developer CLI
          |
          v
       azd init
          |
          v
     azd infra gen
          |
          v
 Configure Bicep and azd environment
          |
          v
     azd provision
          |
          v
 Configure Azure SQL and app secrets
          |
          v
       azd deploy
          |
          v
 Verify URL, logs, and /health endpoint
```

## 13. Important commands to remember

| Command | Meaning |
|---|---|
| `azd version` | Check Azure Developer CLI version. |
| `azd auth login` | Sign in to Azure through azd. |
| `azd init` | Initialize the project for azd. |
| `azd infra gen` | Generate infrastructure files. |
| `azd env new <name>` | Create an azd environment. |
| `azd env get-values` | Display environment values. |
| `az bicep build --file .\infra\main.bicep` | Build and validate the Bicep template. |
| `azd provision --preview` | Preview infrastructure changes. |
| `azd provision` | Provision Azure resources. |
| `azd deploy` | Build and deploy the application. |
| `azd up` | Provision and deploy in one workflow. |
| `az containerapp logs show ...` | View application logs. |

## 14. What I learned

- Azure Developer CLI simplifies deploying applications to Azure.
- `azure.yaml` tells azd how to build and host the application.
- Bicep allows us to define cloud infrastructure as code.
- Azure Container Registry stores the Docker image.
- Azure Container Apps runs the deployed container.
- Azure SQL Database provides the application's cloud database.
- Container Apps secrets help keep sensitive configuration out of source code.
- Application Insights and Log Analytics help monitor the application.
- `azd provision` manages infrastructure, while `azd deploy` deploys application code.
- `azd up` combines both operations into one workflow.
