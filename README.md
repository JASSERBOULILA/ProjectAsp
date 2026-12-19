## Project Setup and Installation

### Requirements

- .NET 10 SDK
- SQL Server or SQL Server Express LocalDB
- Visual Studio or Visual Studio Code

### Database Configuration

The project uses SQL Server and Entity Framework Core.

The connection string is configured in `appsettings.json`.
Update the server name if necessary to match your SQL Server instance.

Database migrations and sample data are applied automatically
when the application starts in Development mode.

### Running the Application

Open a terminal from the solution folder and run:

```powershell
cd RetroGameStore
dotnet restore
dotnet run --launch-profile http
```

Open http://localhost:5057 in your browser.

It is recommended to run the application directly from the
terminal or use Ctrl + F5 in Visual Studio to avoid potential
debugging and Hot Reload issues during image uploads.

If port 5057 is already in use, stop the previous running
instance before launching the application again.

### Demo Accounts

| Role | Email | Password |
|---|---|---|
| Administrator | admin@retro.example | RetroDemo!2026 |
| Customer 1 | customer1@retro.example | RetroDemo!2026 |
| Customer 2 | customer2@retro.example | RetroDemo!2026 |

### Payment

The application supports simulated checkout for demonstration
purposes. No real payment or credit card is required.