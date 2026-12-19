# Retro Games Store — ASP.NET Core MVC

A local classroom project based on the supplied COMP2084 RetroGameStore demo.

## Run in VS Code (Windows)

Requirements: .NET 10 SDK, SQL Server Express LocalDB (or another SQL Server instance), and Git. VS Code is optional.

1. Open SQL Server Management Studio (SSMS) and connect with Windows Authentication to your local SQL Server instance. The default instance for this project is `(localdb)\MSSQLLocalDB`.
2. In `RetroGameStore/appsettings.json`, verify `ConnectionStrings:DefaultConnection` matches the instance you connected to. The database name is `retrogamestore`. If you use SQL Server Express, your server may instead be `.\SQLEXPRESS` (escape the backslash in JSON).
3. From the extracted solution folder, run:

```powershell
cd RetroGameStore
dotnet restore
dotnet run --launch-profile http
```

Open **http://localhost:5057**. The app automatically applies the included SQL Server migrations and seeds the demonstration data in Development. No manual migration command is required. To verify the records, refresh **Databases** in SSMS and expand `retrogamestore`.

In Visual Studio, open `RetroGameStore.slnx`, choose the **http** launch profile, then start the application.

## Demonstration accounts

All three classroom accounts use the password **RetroDemo!2026**.

| Account | Email |
| --- | --- |
| Customer 1 | customer1@retro.example |
| Customer 2 | customer2@retro.example |
| Administrator | admin@retro.example |

These are fictional demo accounts created **only** in Development. Never use these credentials on a publicly deployed store.

## Database records

- 11 distinct games represented by the original supplied product-image files (one duplicate Asteroids image was excluded).
- 5 categories, 2 customer users, 1 administrator.
- 4 sample completed orders, 2 for each customer.
- A new checkout during your screencast creates the fifth completed order.

The original project did not contain a database export. Game titles were taken from the supplied image names; categories, prices, descriptions and order addresses were added as demonstration data. Confirm them against your class lessons if your professor requires the exact original records.

The project uses SQL Server exclusively. Its connection string is configured in `appsettings.json`. No database file is included in the archive; the configured SQL Server database is created and populated by the app during its first Development startup. If there is already a database with existing records, the seeder preserves them where applicable.

SQL Server LocalDB is Windows-specific and a live SQL Server connection has not been exercised here. Verify your connection and permissions on your machine before your screencast.

## Features

- MVC homepage, categories, searchable catalog, product detail, original game photos.
- Anonymous cart, customer-owned cart transfer after login, quantity updates, line removal.
- ASP.NET Core Identity registration, login, logout, Customer and Administrator roles.
- Shipping validation, checkout, local test/demo purchase, atomic order and order-detail creation.
- Customer order history and receipts, administrator review of all orders.
- Administrator-only category and product creation, editing, deletion and optional image upload.
- Form anti-forgery validation, checks on cart/order ownership, prevention of deletion of products referenced by completed orders.
- Completed orders are read-only rather than editable/deletable through public scaffold endpoints.

### Optional external services

The classroom demo uses simulated payment only when running in Development and no Stripe test key is configured. No card data is collected or real charge made.

To use actual Stripe Checkout **test mode**, create your own test key and place it in local user secrets (do not put keys in GitHub):

```powershell
dotnet user-secrets set "Stripe:SecretKey" "sk_test_YOUR_TEST_KEY"
```

Start the HTTPS profile and use Stripe's test checkout. The app verifies the returned session and payment status before it saves the order. The flow is for local test mode only; production deployment would need a persistent payment reference, webhook handling, stronger concurrency controls, deployment security and production configuration.

Google sign-in is optional, configured only when both secrets are present:

```powershell
dotnet user-secrets set "Authentication:Google:ClientId" "YOUR_CLIENT_ID"
dotnet user-secrets set "Authentication:Google:ClientSecret" "YOUR_CLIENT_SECRET"
dotnet dev-certs https --trust
dotnet run --launch-profile https
```

Configure your Google OAuth client to allow the callback URL `https://localhost:7292/signin-google`. External services require your own credentials and have not been tested end-to-end here.

## Record the screencast (around 1–2 minutes)

1. Start the app and open its localhost URL.
2. Log in using Customer 1.
3. Click **Shop**, choose a category or view all games, and open a product.
4. Add a product to the cart and show the total; optionally update its quantity.
5. Select **Proceed to checkout**.
6. Fill in the shipping form using fictional data, then proceed to payment.
7. Click **Complete demo purchase** (or use configured Stripe test mode).
8. Show the completed order receipt and click **Order history**.
9. Optionally log out, sign in as Administrator, and show the five completed orders and product list.

On Windows use the Snipping Tool screen recording feature or another screen recorder. Record the actual locally running application, save the video as MP4, and upload it directly to Blackboard.

## Push to your own GitHub account

From the extracted **solution folder** (the folder containing the README and .slnx):

```powershell
git init
git add .
git commit -m "Complete Retro Games Store"
git branch -M main
```

Create an **empty** repository on GitHub (do not initialize with a README). Choose public or private depending on your instructor's preference, then run:

```powershell
git remote add origin https://github.com/YOUR_USERNAME/RetroGameStore.git
git push -u origin main
```

Replace YOUR_USERNAME with your GitHub username. Verify the repository opens on GitHub, then submit its URL. If private, open repository Settings > Collaborators and invite your professor. The included .gitignore excludes build outputs and local database files. The default configuration and featured game images are included; seed code recreates the demo records after cloning. Keep personal API keys in user secrets, not in the repository.

Review and understand the implementation before submitting it, and follow your course's rules about outside assistance and acknowledgement.
