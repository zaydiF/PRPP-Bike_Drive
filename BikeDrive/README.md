# BikeDrive bicycle catalog

This Russian-language desktop application covers the bicycle store assignment.
It runs on 64-bit Windows 10/11 with .NET Framework 4.8 or newer and uses the
Windows SQLite library (`winsqlite3.dll`).

## Run

```powershell
.\Release\BikeDrive.exe
```

Keep the `Release` directory together. Use **Войти как гость** to open the
catalog without an account. For client, manager, and administrator sign-in,
use the corresponding demo entries in the assignment's `user_import.xlsx`.
The application includes their salted password hashes, not their passwords.

Guests and clients see the catalog. Staff can combine a text query and a
discount range and sort by stock, price, or discount in either direction.
Managers can view orders. Administrators can create, edit, and delete products
and orders. A product linked to an order cannot be deleted. Add or replace a
product image in its edit form; uploaded images are resized to fit 300×200.

The first launch builds the demo database at
`%LOCALAPPDATA%\BikeDrive.Exam2026.Independent\catalog.sqlite3`. New photos
are stored in `Release\Photos`; keep this folder with the database when backing
up user changes. The archive contains no user-created photos or working database.
The input date `30.02.2023` is not a calendar date; it is retained as a missing
order date until an administrator provides the correct date.

For a dedicated test database and photos, use an absolute path:

```powershell
.\Release\BikeDrive.exe --data-dir "$env:TEMP\BikeDrive-preview"
```

## Build and verify

```powershell
.\Build.ps1
.\Build.ps1 -Check
```

The compiler is supplied by .NET Framework. The checks create a disposable
database and cover login and permissions, the discount boundaries, combined
search/filter/sort, product and order changes, referential integrity, and photo
handling. The WPF tests invoke the real view controls and verify role-specific
navigation. No existing catalog is modified.

`Data/schema.sql` and `Data/seed.sql` initialize a new database. The bundled
seed is sufficient for a normal build. To recreate it from the original
assignment import spreadsheets, see `Tools/import_demo.py --help`.

## Documents

- [ER diagram](Docs/BikeDrive-ER.pdf)
- [Application algorithm](Docs/BikeDrive-flowchart.pdf)
- [Functional screenshots](Docs/BikeDrive-screenshots.docx)

Regenerate the screenshots with `.\Build.ps1 -Check -Capture`, then use
`uv run .\Tools\make_docs.py` to rebuild the documents. `uv` and the Python
document libraries are not required to run or build the application.
