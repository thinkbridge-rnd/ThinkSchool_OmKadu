# Resilience (Polly) for calls to Entra ID

The API's only outbound HTTP call is the JWT handler downloading Entra's OpenID metadata and signing keys.
That call goes through a named client, `entra-metadata`, with a resilience pipeline
(`Microsoft.Extensions.Http.Resilience`, built on Polly).

- Config: `Extensions/ResilienceExtensions.cs`
- Wiring: `options.Backchannel = httpFactory.CreateClient("entra-metadata")` in `Extensions/AuthenticationExtensions.cs`
  (only when Entra is configured)

| Layer (outermost first) | Setting |
|---|---|
| Total timeout | 10 s, including all retries |
| Retry | 3 retries, exponential backoff with jitter (network errors, timeouts, 5xx, 408, 429) |
| Circuit breaker | opens at 50% failures over 30 s (min. 5 calls), stays open 30 s |
| Attempt timeout | 3 s per attempt |

Every retry and every circuit state change (open / half-open / closed) is logged. Failures are never swallowed:
when Entra is unreachable the request fails with a 401.

## How to test
1. Run the API (online), then turn Wi-Fi off.
2. Send an auth-required request with an unsigned token whose `iss` is your tenant
   (`https://login.microsoftonline.com/{TenantId}/v2.0`), e.g. `DELETE /api/quotes/1`.
   Use the tenant from your user-secrets, which override `appsettings.json` in Development.
3. Expected: request 1 takes about 4.6 s (3 retries), request 2 about 1 s (circuit opens), later requests fail in
   about 15 ms. The console shows `Entra call failed (attempt N ...)` and `Circuit OPEN for Entra`.

Once Entra's keys have been downloaded successfully they are cached, so retries only show up before the first
successful call. Restart the API to test again.
