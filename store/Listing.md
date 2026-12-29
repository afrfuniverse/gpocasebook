# AFRF GPOCasebook

## Short description

Collect, compare, and archive Windows Group Policy evidence for individual PCs
and Active Directory domains.

## Description

AFRF GPOCasebook helps you investigate Windows Group Policy processing. Collect
evidence from this PC, import exported Windows logs and RSoP files, or select
computers from an Active Directory domain. See event timelines and recorded
policy outcomes, then compare two captures before and after a change.

Review processing times and error trends. Save private notes in your local archive. Export a one-page PDF, HTML or Excel summaries for sharing, or
detailed reports for internal review. Domain scans record which sources each
computer returned and save the evidence available from each computer.

Requires Windows 11 x64. Domain scans use existing Windows credentials and
require access to the selected Active Directory and Windows log sources.

## Features

- Group Policy timeline with Windows event details
- Local collection and EVTX, XML, and RSoP imports
- Read-only Active Directory computer discovery and selected PC collection
- Searchable local archive and before-and-after comparison
- PDF, Excel and HTML reports
- Local case notes, status tracking and a demo with synthetic evidence
- Light and dark themes with English, Persian, Turkish, Russian and Arabic workspace options

## What’s new in 0.5.0

Compare Group Policy errors and warnings across two captures in Event patterns. Filter by event ID, severity or occurrence to see what appeared in one capture or both. Missing channel data is marked separately. Export a local HTML report of visible group totals without event IDs or recorded text.

## What’s new in 0.4.0

Compare two captures and preview just the error and warning totals. Save the difference as a one-page PDF, an Excel table or offline HTML. Captures without events show “No data”. Find AFRF Universe links in About.

## Listing settings

Language English (United States). Suggested category Developer tools. Suggested
price Free.

Privacy policy URL

https://github.com/afrfuniverse/gpocasebook/blob/main/PRIVACY.md

Support URL

https://github.com/afrfuniverse/gpocasebook/issues

## Screenshot captions

- `patterns-en.png` shows how incomplete channel coverage is distinguished from a zero count.

- `timeline.png` shows the recorded Windows event associated with a sample LocalGPO error.
- `comparison.png` shows a before-and-after capture comparison.
- `domain-scan.png` shows per-computer collection results and evidence counts.
