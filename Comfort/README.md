# Comfort furniture catalog

Comfort is a Russian-language Windows desktop application built with WPF and
SQLite for the furniture production assignment. It runs on 64-bit Windows
10/11 with .NET Framework 4.8 or newer. It uses the Windows SQLite library
(`winsqlite3.dll`); no separate database server, connection credentials, or
third-party runtime packages are required.

## Run

From the project root, run:

```powershell
.\Release\Comfort.exe
```

Keep the whole `Release` directory together. In the catalog, a product card
shows its type, name, article, minimum partner price in rubles, main material,
and total production minutes. Click the product details to edit it, or use
**Цехи** on that card to view the assigned workshops and staffing. Select
**Добавить продукцию** to enter a new product. Select **Расчёт сырья** to
calculate material requirements. **Назад** returns to the catalog without
saving an unfinished form.

## Database and backup

The first launch initializes
`%LOCALAPPDATA%\ComfortFurnitureWpf\comfort.sqlite3` from the bundled SQL in
a single transaction. Later launches reuse the saved file; the seed does not
run again. Newly added products have no workshop assignments, so their
production time is `0 мин`. Editing a product does not change its assignments,
and two different products may use the same article.

To use a separate file instead, specify an absolute or relative path:

```powershell
.\Release\Comfort.exe --database ".\.smoke\preview.sqlite3"
```

To back up the catalog, close every instance of the application, then copy
the database file to a backup location. To restore, close all instances,
retain a copy of the existing file, and replace it with the backup at the
same path. To restore the initial demo data, move the current file out of
the data directory while the application is closed and relaunch.

The [ER diagram](Docs/Comfort-ER.pdf) shows the five normalized tables,
their attributes and keys. Prices are integer kopecks. Workshop assignment
durations are stored as integer minutes: the source duration is in hours,
and each fixture duration converts to a whole number of minutes without
rounding. The `product_catalog` view sums the assignments for each product.
Foreign keys are enabled on application connections.

## Build and check

From this directory in PowerShell:

```powershell
powershell.exe -NoProfile -File .\Build.ps1
powershell.exe -NoProfile -File .\Check.ps1
powershell.exe -NoProfile -File .\Check.ps1 -Launch
```

`Build.ps1` uses the installed .NET Framework x64 C# compiler and WPF
assemblies. It refreshes the executable and required runtime files in
`Release`. `Check.ps1` compiles and tests the production data-access and
calculator code against a disposable SQLite database under `.smoke`.
Checks cover import counts, route totals, pricing, validation, foreign keys,
persistent add/edit, duplicate articles, and calculator results and boundaries.
`-Launch` additionally opens and closes the release catalog on an interactive
Windows desktop using a separate disposable file. It does not modify the
default catalog.

For a UI walkthrough using the separate preview database, open the first
product's workshops and verify eight rows and `420 мин`. Add a product using
the existing article `1549922`, verify its catalog entry and empty route,
then edit it and verify the changes after restarting. Try a price of
`12,345` for validation. In the calculator, select **Гостиные** and
**Мебельный щит из массива дерева**; entering `2` items of dimensions `2`
and `3` yields `43`.

## Reproduce the source artifacts

`Database/schema.sql` and `Database/seed.sql` are the schema and demo import
scripts shipped with the application. To prepare a catalog independently,
execute them in that order in one SQLite connection against a new database.
The original workbooks are not needed for a normal build. To regenerate the
seed from the five supplied import workbooks, or the ER PDF from SQLite
metadata, use Python 3.10 or newer:

```powershell
python .\Tools\import_seed.py "<directory containing the five input workbooks>"
python .\Tools\make_er.py
```

The importer uses the original worksheet row order for IDs, preserving the
source names and resolving foreign keys by workbook labels. Whitespace is
normalized for matching only. Material loss is stored as the source numeric
fraction, not multiplied by 100. The importer removes Excel's floating-point
serialization noise before converting hours to minutes and rubles to kopecks.
Build again after regenerating the seed to update the release copy.

The [standalone calculator](Calculator/README.md) documents the public method
and can be copied without the desktop application. The desktop build compiles
the same source and supplies the coefficient and material loss by ID from
the SQLite lookup tables.
