# Phase 0 Research: Indicadores y Reportes PDF

## Technical Decisions

### 1. Native Dependency-Free PDF 1.4 Builder (`ReportPdfBuilder.cs`)
- **Decision**: Implement a self-contained PDF 1.4 binary writer in `DMGoTravel.Application/Features/Reports/ReportPdfBuilder.cs` producing valid `%PDF-1.4` documents directly from `ReportSnapshot`.
- **Rationale**: Eliminates commercial/AGPL licensing risks (e.g., QuestPDF/iText/PDFsharp license caveats noted in `sdd/specs/011-reportes`) and avoids native Linux font/Chrome binary dependencies inside the Docker container on Amazon EC2.
- **Alternatives considered**: Headless Chromium PDF rendering (heavy container footprint); third-party PDF libraries with commercial license gates.

### 2. Durable `ReportSnapshot` Reference Consistency (`DEC-193`)
- **Decision**: Persist `FiltersJson`, `SummaryJson`, `RowsJson`, `ReferenceAtUtc`, `ExpiresAtUtc`, and generated `PdfBytes` in `report_snapshots`.
- **Rationale**: Guarantees the PDF downloaded minutes later matches the exact indicators displayed on screen without silent recalculation.
- **Alternatives considered**: Recomputing aggregates on PDF download (causes mismatch with viewed summary; rejected by `DEC-193`).
