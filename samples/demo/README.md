# Demo portfolios

Four files for the recorded videos (D-432). Each one produces a known result under limit policy version 1
(cash 40 %, fixed income 30 %, shares 25 %, real estate 25 %; alert at 90 % of a limit). Amounts are round,
descriptions and position ids are fictional, and nothing is seeded in the database: the files are uploaded through
the app, so history and telemetry are real. `DemoPortfolioTests` keeps every row of this table true, and fails when a
file in this folder has no expected result there.

Utilization = (class value / total) / limit.

| File | Total (USD) | Cash | Fixed income | Shares | Real estate | Expected result |
| --- | --- | --- | --- | --- | --- | --- |
| `01-compliant.csv` | 4,000,000.00 | 81.25 % | 83.33 % | 85.00 % | 85.00 % | Compliant, no alerts, proposal `NotNeeded` |
| `02-warning.csv` | 4,000,000.00 | 80.00 % | 83.33 % | **92.00 %** | 80.00 % | Warning: one alert (Shares, Warning) |
| `03-breached.csv` | 5,000,000.00 | 75.00 % | 80.00 % | **120.00 %** | 64.00 % | Breached: one alert (Shares, Breached); proposal `Full`, money moves to cash, fixed income and real estate |
| `04-resubmission.csv` | 5,000,000.00 | 82.50 % | 83.33 % | 84.00 % | 84.00 % | Compliant, no alerts: the corrected version of 03 |

## Upload order

1. Before recording: upload `01-compliant.csv` and `02-warning.csv`, each with a different cut-off date.
2. On camera: upload `03-breached.csv` with a third cut-off date.
3. Then upload `04-resubmission.csv` with the **same cut-off date as 03**. It is the correction: it becomes the
   current version for that date, and 03 stays in the history as a previous version.

Uploading the same file again for the same cut-off date returns the existing submission (`duplicate: true`), so use a
fresh cut-off date when you repeat a take.
