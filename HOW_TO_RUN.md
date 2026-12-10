# How to Run on Another Machine

You can run this website on another Windows computer in **one click** without opening Visual Studio or SSMS.

---

## Before Moving to Another Computer

Check that the other computer has:
1. **.NET 8 SDK** (or newer .NET 9 / .NET 10 SDK)
2. **Microsoft SQL Server** (`SQLEXPRESS`, default `.`, or Visual Studio `LocalDB`)

> **Tip for Offline Classrooms:** Copy the **entire folder** onto a USB drive (or `.zip` file) instead of cloning via Git, so the compiled files inside `LuarcaDynamicPortfolio.Mvc/bin` come with it and work even without internet.

---

## Steps on the Presentation Computer

1. Open the project folder.
2. Double-click **`run.bat`**.
3. Wait a few seconds while it:
   - Finds and starts the local SQL Server instance automatically
   - Builds the project
   - Creates `PersonalWebsiteDB` and all tables automatically if it is a fresh computer
   - Opens the website automatically in your browser (`http://localhost:5021`)

4. **Sign In (on a fresh computer):**
   - **Admin account:** `admin` / `Admin123!`
   - **Regular user account:** `user` / `User123!`

*(If the computer already has your `PersonalWebsiteDB` database with your existing accounts, it keeps all of your existing data intact.)*

---

## Optional Command Options

If the computer uses a custom SQL Server name, open Command Prompt in this folder and run:

```bat
run.bat -SqlServer "COMPUTERNAME\SQLEXPRESS"
```

Keep the `run.bat` window open while presenting. Close the window or press **Ctrl + C** when done.
