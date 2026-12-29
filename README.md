# AFRF GPOCasebook

AFRF GPOCasebook is a free, local-first Windows workbench for investigating Group Policy failures, comparing before-and-after captures, and exporting evidence that can be reviewed offline.

**[Install free from Microsoft Store](https://apps.microsoft.com/detail/9N6D294Z5PMZ)** · [Download for Windows x64](https://github.com/afrfuniverse/gpocasebook/releases/latest) · [Build from source](#run-from-source) · [Watch the quick demo](https://youtu.be/UiXlY1ROzfM) · [💖 Sponsor my work](https://github.com/sponsors/afrfuniverse)

![AFRF GPOCasebook overview with synthetic events](docs/images/overview.png)

## Version 0.5.0

**Open demo → Compare → Event patterns** groups Group Policy errors and warnings by channel, event ID and severity. Choose a card to see patterns recorded only in the first capture, only in the second, or in both. Filter by event ID or severity, then select a row for a troubleshooting hint.

The cards count groups. The table shows individual occurrences and their changes. A **Coverage gap** means a channel has no events on one side, so its count and difference are unknown. For example, the demo has no System channel evidence after the change. The missing event 1096 cannot confirm a repair. Check the computer labels, observation windows and collection scope before drawing conclusions.

**Export totals** saves a local HTML summary of the groups visible under your current filters. It contains fixed status and severity labels and group counts. It excludes event IDs, search text, logs, computer names, timestamps, paths and notes.

![Demo comparison of errors by event ID, with a coverage gap](docs/images/patterns-en.png)

[فارسی](docs/images/patterns-fa.png) · [Türkçe](docs/images/patterns-tr.png) · [Русский](docs/images/patterns-ru.png) · [العربية](docs/images/patterns-ar.png)

## Version 0.4.0

Select **Open demo → Compare → Share counts** to preview the number of errors and warnings in two captures. The difference is the later count minus the earlier count. Save a single-page PDF, a numeric Excel table or an offline HTML report. You choose where to save it. A capture without events shows **No data** and leaves its difference unavailable.

The counts report excludes computer names, event messages, policy details, paths, timestamps and notes. The existing detailed reports are still available for private troubleshooting. About includes AFRF Universe and the developer's links.

## Version 0.3.0

- Choose **Open demo** for a pair of built-in examples. Select a finding on the overview to open its event.
- Review matched durations and compare error counts, policy states and named settings exposed in RSoP XML. A missing record only describes that report.
- Use **Case history** for saved computer labels, changes in error counts and private case notes. Trends use the preceding capture with the same label. Different observation periods affect counts.
- Select English, Persian, Turkish, Russian or Arabic in the sidebar. The main workspace supports both light and dark themes. Some advanced dialogs, the extended reference and the reports use English.
- Save a one-page PDF summary or a workbook with separate tabs for runs, events and available comparisons. Raw event fields remain available in detailed HTML.

## Screenshots

| Timeline | Before and after comparison | Active Directory domain scan |
| --- | --- | --- |
| ![Timeline](docs/images/timeline.png) | ![Comparison](docs/images/comparison.png) | ![Domain scan](docs/images/domain-scan.png) |

### More workspace languages

[فارسی](docs/images/fa.png) · [Türkçe](docs/images/tr.png) · [Русский](docs/images/ru.png) · [العربية](docs/images/ar.png)

## What it does

- Collects recent Group Policy Operational and System events from the current computer.
- Captures Resultant Set of Policy (RSoP) evidence through the Windows gpresult tool.
- Imports Group Policy event XML, .evtx exports, and gpresult /x XML files.
- Groups related events into a timeline with channels, record numbers, timestamps, Activity IDs, and recorded fields.
- Saves captures in a local archive and compares the latest User and Computer processing outcomes across two captures.
- Scans selected Active Directory computers with authenticated Windows Event Log and Computer RSoP reads.
- Exports offline HTML and Excel reports with a shareable summary mode and an optional detailed mode.
- Keeps routine processing local. The app does not require an account or publisher telemetry.

## Requirements

- Windows 11 x64
- .NET Framework 4.8, available as part of Windows 11
- An account with the required Windows permissions for any local or remote evidence you choose to collect
- Directory, Event Log, DNS, and remote-management access for Active Directory scans

## Run from source

The repository builds on Windows with an installed .NET SDK.

    git clone https://github.com/afrfuniverse/gpocasebook.git
    Set-Location gpocasebook
    .\Build.ps1 -Test
    .\build\GPOCasebook.exe

Build.ps1 -Test compiles the workbench and setup wizard, runs the regression suite, verifies the installer in an isolated temporary directory, checks reinstall behavior, and confirms archive retention.

## Typical workflow

1. Open **Collect this PC** to inspect the last 24 hours of Group Policy evidence.
2. Use **Import files** when you already have event XML, an .evtx export, or an RSoP XML report.
3. Open an event or RSoP snapshot from the timeline, then use **Save to archive** to keep the capture.
4. Use **Compare** to review changes between a capture from before a repair and a follow-up capture.
5. Use **Export report** to create an offline report. The shareable summary omits computer labels, policy names, and raw event fields. The detailed option includes internal evidence for controlled sharing.

## Active Directory domain scans

Open **Domain scan**, choose the current Windows identity or the Windows **Run as** prompt, enter the domain DNS name, discover enabled computers, and scan the selected machines. Results are shown per computer, including partial captures and unavailable sources. The scan reads up to 300 recent records from each Group Policy log source within the last 24 hours, with up to four computers in flight.

Remote collection depends on the permissions of the selected Windows account and on the DNS, Event Log, RSoP, and remote-management configuration already present in the environment. GPOCasebook does not edit Group Policy or store Windows passwords.

## Local data and privacy

Captures, archives, scan summaries, and exports remain under the Windows profile or the location you choose. Evidence can contain computer names, domain names, user names present in logs, policy names, file paths, timestamps, and event messages. Review reports before sharing them.

The default shareable HTML export removes named computers, named policies, and raw event fields. The archive and detailed exports retain the evidence required for internal troubleshooting. Read the complete [privacy policy](PRIVACY.md) before collecting or sharing production data.

## Repository layout

- src/ — WPF workbench, domain scan, evidence parsing, archive, comparison, and reporting
- setup/ — offline per-user installer
- tests/ — deterministic parser, comparison, archive, report, and installer checks
- docs/images/ — interface screenshots used in this README and Store listing
- examples/ — synthetic before-and-after XML captures
- store/ — MSIX packaging and Microsoft Store submission notes
- assets/ — application and Store icon resources

## Packaged builds

Install [GPOCasebook free from the Microsoft Store](https://apps.microsoft.com/detail/9N6D294Z5PMZ) on Windows 11 x64. See the [release notes](docs/Release-notes.md) for what changed.

To build the classic installer or an MSIX locally, see [Run from source](#run-from-source) and the [Store packaging guide](store/README.md).

## License

GPOCasebook is released under the [MIT License](LICENSE).

## Support

- [Open an issue](https://github.com/afrfuniverse/gpocasebook/issues)
- [Privacy policy](PRIVACY.md)
- [Microsoft Group Policy troubleshooting guidance](https://learn.microsoft.com/en-us/troubleshoot/windows-server/group-policy/applying-group-policy-troubleshooting-guidance)

Built by [Alireza Foroughifar](https://github.com/afrfuniverse).
