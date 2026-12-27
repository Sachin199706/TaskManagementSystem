# TaskManagementSystem

A task manager with an Angular 17 frontend and .NET 8 services behind an Ocelot API gateway.
The full design is in `ProjectInfo/TaskManagement_Architecture.docx`.

| Part | Address | Status |
| --- | --- | --- |
| Angular app | http://localhost:4200 | Ready |
| API gateway | http://localhost:5000 | Ready |
| User service (login, register, users) | http://localhost:5002 | Ready |
| Task service (tasks, admin metrics, audit log) | http://localhost:5001 | Ready |
| Notification service (bell, live updates) | http://localhost:5003 | Ready |

The Task service tells the Notification service what happened through RabbitMQ. If RabbitMQ is down, tasks
still work and the notifications arrive once it is back.

Three more parts are optional. Without them everything else works:

- **Redis** keeps task pages and search results for up to a minute, or until any task changes.
- **Elasticsearch** searches descriptions as well as titles and allows small typos. Without it, only titles are searched.
- **SendGrid** emails people about new subtasks, assignments, status changes and comments.

## First-time setup

You need the .NET 8 SDK, Node.js 18 or 20, SQL Server on `localhost` with Windows sign-in, and
RabbitMQ on `localhost`. With Docker, this starts RabbitMQ:

```powershell
docker run -d --name rabbitmq -p 5672:5672 -p 15672:15672 rabbitmq:3-management
```

And these start the optional Redis and Elasticsearch, for use on your own machine only, because they have
no password:

```powershell
docker run -d --name redis -p 127.0.0.1:6379:6379 redis:7-alpine
docker run -d --name elasticsearch -p 127.0.0.1:9200:9200 -e discovery.type=single-node -e xpack.security.enabled=false -e ES_JAVA_OPTS="-Xms512m -Xmx512m" elasticsearch:8.17.0
```

Each service has its own database, set by `ConnectionStrings:Database` in its `appsettings.json`.
For a different server, change it there. Do not put it in the shared secrets below, because all services
would then use the same database.

The JWT signing key and the first admin's password are not in the repository. Set them once on your
machine, from the repository root. The gateway and all services share these secrets.

```powershell
$key = [guid]::NewGuid().ToString("N") + [guid]::NewGuid().ToString("N")
dotnet user-secrets set "Jwt:Key" $key --project backend/src/Services/UserService/UserService.API
dotnet user-secrets set "SeedAdmin:Password" "<choose a password>" --project backend/src/Services/UserService/UserService.API
```

To send emails, create a SendGrid account, verify a sender address there, and set these two. Without the
key, no emails are sent.

```powershell
dotnet user-secrets set "SendGrid:ApiKey" "<your key>" --project backend/src/Services/NotificationService/NotificationService.API
dotnet user-secrets set "SendGrid:From" "<your verified address>" --project backend/src/Services/NotificationService/NotificationService.API
```

For a SendGrid account in the EU region, also set `SendGrid:Host` to `https://api.eu.sendgrid.com`.
Set `App:Url` in the Notification service to the address of the Angular app, which the links in emails use.

Outside development, set the environment variable `Jwt__Key` to the same value for all of them, and
`RabbitMQ__Host`, `RabbitMQ__Port`, `RabbitMQ__Username` and `RabbitMQ__Password` for a broker of your own. The
Task service also takes `Redis__ConnectionString` and `Elasticsearch__Url`.

## Run

Use one terminal for each:

```powershell
dotnet run --project backend/src/Services/UserService/UserService.API --launch-profile http
dotnet run --project backend/src/Services/TaskService/TaskService.API --launch-profile http
dotnet run --project backend/src/Services/NotificationService/NotificationService.API --launch-profile http
dotnet run --project backend/src/APIGateway --launch-profile http
cd frontend/Task_Management_System; npm install; npm start
```

On their first start the services create the `UserDb`, `TaskDb` and `NotificationDb` databases, and the user service adds an `admin` user with the password
you chose. Accounts made on the Register page are always normal users. An admin can promote them.

## Test

```powershell
dotnet test backend/tests/UserService.IntegrationTests
dotnet test backend/tests/TaskService.IntegrationTests
dotnet test backend/tests/NotificationService.IntegrationTests
dotnet test backend/tests/APIGateway.IntegrationTests
dotnet test backend/tests/System.IntegrationTests
cd frontend/Task_Management_System; npm test
```

`System.IntegrationTests` needs Docker. It starts its own SQL Server, RabbitMQ, Redis and Elasticsearch, and removes
them afterwards. The other tests need nothing installed.

GitHub also runs all of these tests on every pull request and on every push to `main`.
