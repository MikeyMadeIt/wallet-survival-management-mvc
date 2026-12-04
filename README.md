# Wallet Survival Management

ASP.NET Core MVC application targeting .NET 10. It uses Entity Framework Core with SQLite and Razor views.

## Run locally or in GitHub Codespaces

Install the .NET 10 SDK, then run these commands from the repository root:

```sh
dotnet restore
dotnet build
dotnet run --project src/WalletSurvivalManagement.Web
```

The application listens at the local URL printed by `dotnet run`.

## Project layout

- `Controllers`, `Models`, `ViewModels`, and `Views` contain the MVC presentation layer.
- `Services` and `Repositories` are split into `Interfaces` and `Implementations` for future application and data access logic.
- `Data` contains the EF Core context. `DataStructures` and `Algorithms` are available for future domain utilities.
- `wwwroot/css`, `wwwroot/js`, and `wwwroot/images` contain frontend assets.
- `App_Data` is the application data directory.

The SQLite file path is based on the web project's content root and is `App_Data/wallet-survival-management.db`. The directory is created at startup. The `InitialCreate` migration defines the wallet, transaction, budget, savings goal, and savings contribution tables. Apply it with:

```sh
dotnet tool restore
dotnet ef database update --project src/WalletSurvivalManagement.Web
```

The application does not apply migrations automatically at startup.

## EF Core tooling

The repository includes a local `dotnet-ef` tool manifest. Restore its tool with `dotnet tool restore` when you need to create or apply migrations.
