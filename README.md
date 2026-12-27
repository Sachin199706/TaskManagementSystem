# TaskManagementSystem

A task manager with an Angular 17 frontend and .NET 8 services behind an Ocelot API gateway.
The full design is in `ProjectInfo/TaskManagement_Architecture.docx`.

| Part | Address | Status |
| --- | --- | --- |
| Angular app | http://localhost:4200 | Ready |
| API gateway | http://localhost:5000 | Ready |
| User service (login, register, users) | http://localhost:5002 | Ready |
| Task service (tasks, admin metrics, audit log) | http://localhost:5001 | Not built yet |
| Notification service (SignalR) | http://localhost:5003 | Not built yet |

Until the Task service exists, the task pages open but cannot load or save anything.

## First-time setup

You need the .NET 8 SDK, Node.js 18 or 20, and SQL Server on `localhost` with Windows sign-in.
For a different server, set `ConnectionStrings:Database` the same way as the secrets below.

The JWT signing key and the first admin's password are not in the repository. Set them once on your
machine, from the repository root. The gateway and the user service share these secrets.

```powershell
$key = [guid]::NewGuid().ToString("N") + [guid]::NewGuid().ToString("N")
dotnet user-secrets set "Jwt:Key" $key --project backend/src/Services/UserService/UserService.API
dotnet user-secrets set "SeedAdmin:Password" "<choose a password>" --project backend/src/Services/UserService/UserService.API
```

Outside development, set the environment variable `Jwt__Key` to the same value for both.

## Run

Use one terminal for each:

```powershell
dotnet run --project backend/src/Services/UserService/UserService.API --launch-profile http
dotnet run --project backend/src/APIGateway --launch-profile http
cd frontend/Task_Management_System; npm install; npm start
```

On its first start the user service creates the `UserDb` database and an `admin` user with the password
you chose. Accounts made on the Register page are always normal users. An admin can promote them.

## Test

```powershell
dotnet test backend/tests/UserService.IntegrationTests
cd frontend/Task_Management_System; npm test
```
