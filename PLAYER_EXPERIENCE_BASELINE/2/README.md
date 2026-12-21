# Phase 2 verification - 20 December 2026

`dotnet build DNDStronghold-WinForms/DNDStrongholdApp --no-incremental`: 477 warnings (unchanged), 0 errors. `dotnet test DNDStronghold-WinForms/DNDStrongholdApp.Tests`: 848 passed, 0 failed or skipped. Ran `sim` against an isolated copy under the app's `bin/Debug` so the earlier report was preserved. The populated run started with 23 residents and reached week 30 without exceptions. An earlier copy outside the project started with the fallback single resident and was not used as populated evidence.

## Behavioral checks

`ResourceForecastTests.cs` adds 11 cases. They cover exact depletion, break-even, zero stock, widened projection and coverage, unknown cargo, a due caravan excluded from the food gate, material competition, payroll vs structural bankruptcy and a timed income expiring. After a turn, adding 50 Luxury changed the latest projection by 50. After another turn, the first report retained its original stock and rates; removing its saved outlook returned no forecast.

`Services/ResourceForecastService.cs` reads displayed rates. `Services/UpkeepService.cs` reports gaps at the point of allocation, without changing priority or using that calculation to replace displayed rates. `MainDashboard.PayrollAndRationing.cs` shares the original food predicate. No change to turn sequencing, saves, catalogs or dependencies.

`Forms/ResourceForecastDialog.cs` separates the constant-rate trend from actual checks, scheduled cargo, weekly causes and net stock changes since the report. The latter is a balance difference, not an itemized transaction log. `MainDashboard.ResourcesTab.cs` and `MainDashboard.WeeklyReportTab.cs` open it. `MainDashboard.TradeTab.cs` restores a route by ID. A two-route check exposed a stale first selection; the helper now clears it before selecting the requested route.

## Desktop evidence

Local STA harness, real WinForms controls with disposable populated data and synthetic report snapshots. Primary desktop 1920 x 1080, 125% (120 DPI), working area 1920 x 1020. Small captures have DM tools on; normal captures have them off.

| Surface | Before: small / normal | After: small / normal | Forecast: minimum / normal |
|---|---|---|---|
| Resources | [1200](before/resources-small.png) / [1440](before/resources.png) | [1200](after/resources-small.png) / [1440](after/resources.png) | [560](after/resources-food-small.png) / [800](after/resources-food.png) |
| Weekly Report | [1200](before/report-small.png) / [1440](before/report.png) | [1200](after/report-small.png) / [1440](after/report.png) | [560](after/report-food-small.png) / [800](after/report-food.png) |

- Exercised 1200 x 800 and 1440 x 960, maximize/restore, near-edge parent, forecast 800 x 670 and 560 x 440. Checked long names, signed three-digit changes, both source lists, DM controls, [empty sources](after/luxury.png), [payroll](after/gold.png) and [material competition](after/materials.png).
- Tab reached Forecast and navigation buttons. Enter/Space opened forecasts; Escape returned focus to the selected resource. Serialized campaign state matched before and after dismissal from each tab. Verified building, Trade and route navigation, and that payroll and emergency rations opened only after the forecast closed. Cancelled both management dialogs.
- Switching report weeks retained the selected resource. [Saved](after/archive1.png) and [unavailable](after/archive2.png) forecasts offered only Close. The original report double-click handler still navigated to Resources.

Other native resolutions, mixed-monitor transfers, other scaling factors and exhaustive keyboard traversal remain unverified. These were control-driven checks, not a manual mouse study. Next unchecked item: Phase 3 next-action resolution.
