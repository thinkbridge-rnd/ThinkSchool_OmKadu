# Steps
1. Steps are check docker
2. publish container images
3. check image exists
4. check all secrets and configs are set
5. run SQL Server in another container by setting DB_Password
6. run our container
7. hit /health
8. check 200 OK

# Containerize QuotesApi Using .NET 10

## 1. What is Containerization?

Containerization means packaging an application with the runtime environment it needs so it can run consistently on different machines.

Normally, we use a Dockerfile to create a Docker image. However, .NET 10 supports creating container images directly using the .NET SDK without writing a Dockerfile.

### Why do we use containers?

- The application runs in an isolated environment.
- Developers can run the same application on different machines.
- We don't need to install the complete .NET environment inside the host machine.
- It makes application deployment easier.
- It reduces environment-related problems.

---

## 2. Configure Container Properties

Open `QuotesApi.csproj`.

Inside the existing `PropertyGroup`, add:

```xml
<ContainerRepository>quotes-api</ContainerRepository>
<ContainerImageTag>0.1.0</ContainerImageTag>
<ContainerBaseImage>mcr.microsoft.com/dotnet/aspnet:10.0</ContainerBaseImage>
```

### Meaning of these properties

| Property | Meaning |
|---|---|
| ContainerRepository | Docker image name |
| ContainerImageTag | Image version |
| ContainerBaseImage | Base image used to run the application |

We initially tried Alpine:

```xml
<ContainerBaseImage>mcr.microsoft.com/dotnet/aspnet:10.0-alpine</ContainerBaseImage>
```

But encountered a globalization error with SQL Server. We switched to the standard .NET 10 image for better compatibility.

---

## 3. Check Docker Installation

Check whether Docker is installed:

```bash
docker --version
```

Check whether Docker Engine is running:

```bash
docker info
```

Docker Desktop must be running before publishing the image to the local Docker daemon.

---

## 4. Publish the Container Image

Open the terminal in the folder containing `QuotesApi.csproj`.

Run:

```bash
dotnet publish --os linux --arch x64 /t:PublishContainer
```

### Understanding the command

| Command | Purpose |
|---|---|
| dotnet publish | Builds and prepares the application for deployment |
| --os linux | Targets Linux |
| --arch x64 | Targets 64-bit x86 architecture |
| /t:PublishContainer | Creates the container image |

The .NET SDK creates the Docker image and stores it in the local Docker daemon.

No Dockerfile or `docker build` command is required.

---

## 5. Verify the Docker Image

Run:

```bash
docker images
```

We should see an image similar to:

```text
REPOSITORY     TAG
quotes-api     0.1.0
```

### Image vs Container

- **Image:** A packaged application template.
- **Container:** A running instance created from an image.

One image can be used to create multiple containers.

---

## 6. Why Did the First Container Fail?

Initially, the application failed with:

```text
Configuration value 'Jwt:SigningKey' is required.
```

### Reason

When running locally, .NET can load configuration from User Secrets.

Docker containers do not automatically receive local User Secrets.

### Solution: Environment Variables

.NET configuration uses double underscores (`__`) to represent colons (`:`).

For example:

| .NET Configuration | Environment Variable |
|---|---|
| Jwt:SigningKey | Jwt__SigningKey |
| ConnectionStrings:DefaultConnection | ConnectionStrings__DefaultConnection |

We passed the JWT signing key when starting the container:

```bash
-e "Jwt__SigningKey=YOUR_SECRET_KEY"
```

Secrets should be supplied at runtime, not hardcoded into source code or Docker images.

---

## 7. Create a Docker Network

We needed two separate containers:

1. QuotesApi
2. SQL Server

Create a network:

```bash
docker network create quotes-network
```

A Docker network allows containers to communicate with each other using their container names.

---

## 8. Run SQL Server in Docker

Our original connection string used Windows LocalDB:

```text
Server=(localdb)\MSSQLLocalDB;Database=QuotesDb;Trusted_Connection=True;TrustServerCertificate=True
```

### Why did it fail?

LocalDB is a Windows-specific SQL Server feature. It is not supported inside a Linux container.

### Solution

We ran SQL Server in a separate Docker container:

```bash
docker run -d --name quotes-db --network quotes-network -e "ACCEPT_EULA=Y" -e "MSSQL_SA_PASSWORD=YOUR_STRONG_PASSWORD" -p 1433:1433 mcr.microsoft.com/mssql/server:2022-latest
```

Check running containers:

```bash
docker ps
```

Check SQL Server logs:

```bash
docker logs quotes-db
```

Wait until SQL Server is ready to accept connections.

---

## 9. Update the Database Connection String

For Docker, we use the SQL Server container name instead of LocalDB.

New connection string:

```text
Server=quotes-db,1433;Database=QuotesDb;User Id=sa;Password=YOUR_DB_PASSWORD;TrustServerCertificate=True
```

### Important differences

| LocalDB | Docker SQL Server |
|---|---|
| (localdb)\MSSQLLocalDB | quotes-db,1433 |
| Trusted_Connection=True | User Id=sa |
| Windows LocalDB | SQL Server container |

We don't need to hardcode this connection string in `appsettings.json`.

We can pass it through an environment variable when running the API.

---

## 10. Run QuotesApi Container

First, remove any old API container:

```bash
docker stop quotes-api-container
docker rm quotes-api-container
```

In PowerShell, define the credentials:

```powershell
$jwtKey = "YOUR_NEW_JWT_KEY"
$dbPassword = "YOUR_DB_PASSWORD"
```

Start the API:

```powershell
docker run --name quotes-api-container --network quotes-network -p 8080:8080 -e "Jwt__SigningKey=$jwtKey" -e "ConnectionStrings__DefaultConnection=Server=quotes-db,1433;Database=QuotesDb;User Id=sa;Password=$dbPassword;TrustServerCertificate=True" quotes-api:0.1.0
```

### Understanding the command

| Option | Purpose |
|---|---|
| --name | Assigns a name to the container |
| --network | Connects it to a Docker network |
| -p 8080:8080 | Maps host port 8080 to container port 8080 |
| -e | Passes environment variables |
| quotes-api:0.1.0 | Specifies the Docker image |

The application uses:

```csharp
db.Database.Migrate();
```

This applies the EF Core migrations when the application starts, creating or updating the database schema.

---

## 11. Problems Encountered and Their Solutions

### Problem 1: Missing JWT Signing Key

Error:

```text
Configuration value 'Jwt:SigningKey' is required.
```

Reason: Docker doesn't automatically receive local .NET User Secrets.

Solution: Pass the key using:

```text
Jwt__SigningKey
```

### Problem 2: Docker Container Name Conflict

Error:

```text
The container name is already in use.
```

Reason: Stopping a container does not delete it.

Solution:

```bash
docker stop quotes-api-container
docker rm quotes-api-container
```

### Problem 3: LocalDB Not Supported

Error:

```text
LocalDB is not supported on this platform.
```

Reason: LocalDB is Windows-specific, while our container runs Linux.

Solution: Run SQL Server in a separate Docker container and connect using `quotes-db,1433`.

### Problem 4: Health Endpoint Returned 404

Reason: The `/health` endpoint was not registered in the application or the old image was being used.

Solution: Register the endpoint in `Program.cs`:

```csharp
app.MapGet("/health", () => Results.Ok(new
{
    status = "Healthy"
}));
```

Place it before:

```csharp
app.Run();
```

Then publish the updated image and recreate the API container.

### Problem 5: Wrong Docker Image

We had two different images:

```text
quotesapi:latest
quotes-api:0.1.0
```

They are different image names and tags.

We were publishing one image but running the other.

Solution: Run the image that was actually generated by the latest publish command:

```bash
docker run ... quotes-api:0.1.0
```

### Problem 6: Globalization Invariant Mode

Error:

```text
Globalization Invariant Mode is not supported.
```

Reason: The Alpine image lacked the globalization support required by our SQL Server client.

Solution: Changed the base image from:

```xml
<ContainerBaseImage>mcr.microsoft.com/dotnet/aspnet:10.0-alpine</ContainerBaseImage>
```

To:

```xml
<ContainerBaseImage>mcr.microsoft.com/dotnet/aspnet:10.0</ContainerBaseImage>
```

Then published the image again.

---

## 12. Verify the Application

Check both containers:

```bash
docker ps
```

Expected containers:

```text
quotes-api-container
quotes-db
```

Test the health endpoint:

```text
http://localhost:8080/health
```

Expected response:

```json
{
  "status": "Healthy"
}
```

Test the actual API:

```text
http://localhost:8080/api/quotes
```

If the request succeeds, it confirms that the real API is running inside Docker.

Check application logs:

```bash
docker logs quotes-api-container
```

---

## 13. Important Docker Commands for Revision

| Command | Purpose |
|---|---|
| docker --version | Check Docker version |
| docker info | Check Docker Engine |
| docker images | List available images |
| docker ps | List running containers |
| docker ps -a | List all containers |
| docker run | Create and start a container |
| docker stop | Stop a container |
| docker start | Start an existing stopped container |
| docker rm | Remove a container |
| docker rmi | Remove an image |
| docker logs | View container logs |
| docker network create | Create a Docker network |
| docker network ls | List Docker networks |

---

## 14. What Did I Learn?

I learned how to create a Docker image directly using the .NET 10 SDK without writing a Dockerfile. I also learned how to run QuotesApi and SQL Server in separate containers, connect them using a Docker network, and pass configuration and secrets through environment variables.

## 15. What Could Break This?

- Missing JWT signing key or database configuration.
- Docker Desktop not running.
- Incorrect database connection string.
- SQL Server container not running or not ready.
- Wrong Docker image name or tag.
- Incorrect port mapping.
- Missing migrations or database tables.
- Linux compatibility or globalization issues.
- Incorrect Docker network configuration.

## Final Takeaway

We successfully containerized QuotesApi using the built-in .NET 10 container publishing feature.

Our application runs in one Linux container, SQL Server runs in another container, and both communicate through a Docker network.

We verified the application using the `/health` endpoint and the actual `/api/quotes` endpoint.