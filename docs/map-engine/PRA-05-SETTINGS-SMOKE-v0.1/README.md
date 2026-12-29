# PRA-05 — Settings page real-window smoke (Windows, 2026-12-29)

This record verifies the product Settings page in the real `WorldView.Desktop.exe` process
through Windows UI Automation and visual screenshot observation. It is a local manual smoke,
not an independent review or production acceptance.

## Environment

| Item | Value |
|---|---|
| OS | Windows 11 x64 (local developer machine) |
| Revision | `master` @ `a37fb27d` |
| App | `src/WorldView.Desktop/bin/Debug/net11.0/WorldView.Desktop.exe` |
| Fixture | temporary `pra05-runtime.wvproject` (I7 real content / I7 populated map), already in recent projects |
| Preference file | `%LOCALAPPDATA%\WorldView\preferences\app-settings.json` |

## Procedure and observed result — PASS

1. Launched `WorldView.Desktop.exe` and opened the recent `pra05-runtime.wvproject` project
   from Project Home; project workspace opened on `Map Editor`.
2. Selected the `Settings` tab. UI Automation exposed:
   - `SETTINGS` / `设置` heading;
   - checkbox `LowZoomPerformanceModeCheckBox` `"低缩放大图性能模式"` with `Value: false`;
   - status text `SettingsStatusText` = `设置已保存在本机；重新打开地图后生效。`;
   - `LowZoomBudgetComboBox` disabled, showing `50,000（推荐，保留细节最多）`.
3. Toggled the checkbox through the real control. AX updated checkbox `Value: true` and the
   budget combobox became enabled.
4. Opened the budget combobox, moved to `20,000（更省性能）` and confirmed. AX updated
   combobox value to `20,000（更省性能）`.
5. Read the persisted preference file from disk:
   ```json
   {
     "LowZoomPerformanceModeEnabled": true,
     "LowZoomMaxDrawItems": 20000
   }
   ```
6. Closed and relaunched the app, reopened the same project, and selected `Settings` again.
   AX showed checkbox `Value: true` and combobox `20,000（更省性能）`, confirming restart
   persistence.
7. Switched back to `Map Editor`, opened `I7 populated map` while the mode was enabled.
   Status bar reported `工作区「I7 populated map」… 已打开。场景已发布（快照 v1）。`, zoom
   readout `267%`, four geometry/label sources rendered without errors; `I7 populated map`
   has far fewer than 20,000 candidates so the budget does not suppress items and rendering
   stays equivalent to identity.
8. Restored the machine's preference file to its pre-test state (absent = defaults off) after
   the smoke; test fixture and preference file were not committed.

## Scope note

- This smoke validates the Settings page controls, disk persistence, restart restoration and
  opening a map with the persisted mode enabled. It does not exercise a 500k-feature map in
  the real window (synthetic 500k fixtures have no `.wvproject` export path); low-zoom
  suppression visuals remain covered by the headless review in
  `PRA-05-OVERVIEW-VISIBLE-SET-REVIEW-v0.1`.
- No binary screenshot is committed in this directory; the observation record above is the
  evidence. Budget values remain unfrozen and independent review is still pending.