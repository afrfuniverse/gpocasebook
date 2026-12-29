# AFRF GPOCasebook privacy policy

Updated December 29, 2026.

GPOCasebook is a Windows desktop application published by Alireza Foroughifar. It helps you investigate Windows Group Policy by reading evidence you select or are authorized to access. This policy describes the information the app handles during normal use.

## Information the app can handle

Depending on the actions you choose, evidence can include:

- computer, domain, and Windows user names present in logs
- Group Policy event messages, record numbers, channels, timestamps, Activity IDs, and policy names
- file paths and reported Group Policy or RSoP results
- the contents of event XML, EVTX exports, and gpresult /x XML files you import

## Collection and storage

- **Local collection** reads Group Policy event channels on the current computer and requests an RSoP report through the Windows gpresult tool.
- **Imports** read only files you select.
- **Domain scans** use authenticated Windows directory, Event Log, and Computer RSoP queries against the domain and computers you select.
- **Alternate credentials** are handled by the Windows Run as prompt. GPOCasebook does not receive or store the password entered for that Windows logon session.
- Captures, archives, scan summaries, and exported reports are stored under your Windows profile or at the destination you choose.

The app does not require an account and sends no publisher telemetry during routine use. Windows and Microsoft services may process data according to their own settings when you use them.

## Sharing

Event patterns groups existing evidence in memory. Export totals creates a local HTML file with fixed labels and group counts for the selected filters. Event identifiers, original text and filter values are excluded. Review a narrowly filtered report before sharing, since its totals may still describe a single event group.

Share counts works locally. Its report contains fixed labels, error and warning counts for the two selected captures, and their differences where available. It excludes event text, identifiers, dates, paths, computer and policy names, and notes. You choose where to save it and whether to share it.

Review notes and case status are stored in plain text under the local archive’s Reviews folder. They are excluded from the generated reports. Keep that folder private. Removing a capture file does not remove its separate notes. Language and theme preferences are stored locally. External links in About open in your browser when selected.

The one-page PDF and default HTML and Excel summaries omit named computers, named policies, and raw event fields. Detailed reports, domain scan summaries, archive files, and imported evidence can contain internal troubleshooting data. Review every file before sending it to another person or attaching it to a public issue.

You control access to local archives and can delete archive files or exports. GPOCasebook does not edit Group Policy, install a background service, or store Windows passwords.

## Contact

For privacy questions or support, open an issue at [github.com/afrfuniverse/gpocasebook/issues](https://github.com/afrfuniverse/gpocasebook/issues). Do not include confidential logs or credentials in a public issue.
