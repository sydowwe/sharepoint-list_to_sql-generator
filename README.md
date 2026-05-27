# SharePoint → PostgreSQL Migrator

A profile-driven console tool that reads a SharePoint list export (CSV, XLSX, or JSON), cleans and validates the data, and writes ready-to-run `.sql` files for a PostgreSQL database managed by EF Core.

The tool never creates tables — it only emits `INSERT` statements. Your EF Core migrations own the schema.

---

## Table of contents

- [Requirements](#requirements)
- [Quick start](#quick-start)
- [Commands](#commands)
  - [init](#migrate-init)
  - [validate](#migrate-validate)
  - [run](#migrate-run)
  - [batch](#migrate-batch)
- [Profile reference](#profile-reference)
  - [source](#source)
  - [defaults](#defaults)
  - [targets](#targets)
  - [columns](#columns)
- [Column types](#column-types)
- [String transforms](#string-transforms)
- [SharePoint quirks](#sharepoint-quirks)
- [Conflict handling](#conflict-handling)
- [Outputs](#outputs)
- [Cross-list FK pattern](#cross-list-fk-pattern)
- [Running tests](#running-tests)

---

## Requirements

- .NET 10 SDK
- PostgreSQL database already migrated with EF Core (tables must exist before you run the SQL)

---

## Quick start

```
# 1. Export your SharePoint list to CSV (e.g. Clients.csv)

# 2. Scaffold a starter profile from the file headers
dotnet run -- init --input Clients.csv --out clients.json

# 3. Edit clients.json — map columns, set types, add transforms

# 4. Pre-flight check (no SQL written yet)
dotnet run -- validate --profile clients.json

# 5. Test with 5 rows, dry-run (SQL is generated then deleted, reports kept)
dotnet run -- run --profile clients.json --sample 5 --dry-run

# 6. Full run
dotnet run -- run --profile clients.json --out ./out

# 7. Apply to the database
psql -U postgres -d mydb -f ./out/001_client.sql
```

---

## Commands

### `migrate init`

Reads the headers from an export file and scaffolds a starter profile JSON. Edit the output before using it.

```
migrate init --input <file> [--out <profile.json>]
```

| Option | Description |
|--------|-------------|
| `--input` | SharePoint export file (CSV, XLSX, or JSON) |
| `--out` | Write scaffolded profile to this path. Omit to print to stdout. |

**Example**

```
dotnet run -- init --input exports/Clients.csv --out profiles/clients.json
```

The scaffolder skips known SharePoint system columns (`ContentTypeId`, `Edit`, `_x0020_`-encoded names, etc.) and generates a column entry for every data column it finds.

---

### `migrate validate`

Runs a pre-flight check: validates the profile JSON and diffs it against the input file headers. No SQL is written.

```
migrate validate --profile <profile.json> [--input <file>]
```

| Option | Description |
|--------|-------------|
| `--profile` | Path to the mapping profile |
| `--input` | Override the file path from the profile |

The check reports:

- **ERROR** — a profile column references a source column that does not exist in the file (hard stop)
- **WARN** — an input column is not mapped by any target (harmless, just informational)

Exit code is `3` if there are errors, `0` if clean.

---

### `migrate run`

Runs the full pipeline: parse → transform → validate → coerce → emit SQL.

```
migrate run --profile <profile.json> [--input <file>] [--out <dir>] [--sample N] [--dry-run] [--verbose]
```

| Option | Default | Description |
|--------|---------|-------------|
| `--profile` | *(required)* | Path to the mapping profile |
| `--input` | value from profile | Override the source file path |
| `--out` | `./out` | Output directory |
| `--sample N` | all rows | Process only the first N rows |
| `--dry-run` | false | Generate SQL files then delete them (reports are kept) |
| `--verbose` | false | Extra logging |

**Example**

```
dotnet run -- run --profile profiles/clients.json --out ./out
```

Outputs written to `--out`:

```
out/
  001_client.sql
  002_client_address.sql
  003_client_tag.sql
  migration_report.json
  rejected_rows.csv
```

The files are numbered by the order of `targets` in the profile. Each `.sql` is wrapped in `BEGIN; ... COMMIT;` with batched `INSERT ... VALUES (...)` statements. Every batch is prefixed with a comment showing the source row range.

---

### `migrate batch`

Runs multiple profiles sequentially in the declared order. Useful when migrating related lists that have FK dependencies (run the parent profile first).

```
migrate batch --config <batch.json> [--out <dir>] [--continue-on-error] [--dry-run] [--verbose]
```

| Option | Default | Description |
|--------|---------|-------------|
| `--config` | *(required)* | Path to the batch config JSON |
| `--out` | value from config | Override the output root directory |
| `--continue-on-error` | false | Keep running remaining profiles if one fails |
| `--dry-run` | false | Dry-run mode for all profiles |

**Batch config format (`batch.json`)**

```json
{
  "profiles": [
    "profiles/clients.json",
    "profiles/orders.json"
  ],
  "out": "./out",
  "continueOnError": false
}
```

Each profile gets its own subdirectory numbered by sequence:

```
out/
  001_clients/
    001_client.sql
    migration_report.json
    rejected_rows.csv
  002_orders/
    001_order.sql
    migration_report.json
    rejected_rows.csv
  batch_report.json
  all_rejected_rows.csv    ← rejected rows from all profiles merged
```

**Example**

```
dotnet run -- batch --config samples/batch.json --out ./out
```

---

## Profile reference

A profile is a JSON file that describes one source file and the one or more target tables it maps into.

```json
{
  "source": { ... },
  "defaults": { ... },
  "naturalKey": ["Email"],
  "targets": [ ... ]
}
```

### `source`

```json
"source": {
  "file": "exports/Clients.csv",
  "format": "csv",
  "delimiter": ",",
  "encoding": "utf-8",
  "culture": "sk-SK",
  "skipSystemColumns": true
}
```

| Field | Default | Description |
|-------|---------|-------------|
| `file` | *(required)* | Path to the export file, relative to the profile |
| `format` | `"csv"` | `csv`, `xlsx`, or `json` |
| `delimiter` | `","` | CSV delimiter character |
| `encoding` | `"utf-8"` | File encoding |
| `culture` | `"sk-SK"` | Culture used for date and decimal parsing (e.g. comma decimals, Slovak dates) |
| `skipSystemColumns` | `true` | Silently ignore SharePoint system columns during pre-flight |

### `defaults`

Applied to every column unless overridden at the column level.

```json
"defaults": {
  "stringTransforms": ["trim", "collapseWhitespace", "normalizeUnicode", "stripControlChars"],
  "emptyStringAsNull": true,
  "onConflict": "doNothing",
  "conflictKey": ["legacy_sp_id"],
  "batchSize": 500
}
```

| Field | Default | Description |
|-------|---------|-------------|
| `stringTransforms` | `["trim","collapseWhitespace","normalizeUnicode","stripControlChars"]` | Transforms applied to all `text`, `enum`, and `lookup` columns |
| `emptyStringAsNull` | `true` | Treat empty strings as `NULL` |
| `onConflict` | `"doNothing"` | `doNothing`, `doUpdate`, or `fail` |
| `conflictKey` | `["legacy_sp_id"]` | Column(s) for the `ON CONFLICT (...)` clause |
| `batchSize` | `500` | Rows per `INSERT ... VALUES` chunk |

### `naturalKey`

Optional list of source column names used to detect duplicate rows before processing. Duplicates are reported as warnings (the run continues).

```json
"naturalKey": ["Email"]
```

### `targets`

An array of target table definitions. Each target writes one numbered `.sql` file.

```json
{
  "table": "client",
  "schema": "public",
  "onConflict": "doUpdate",
  "conflictKey": ["email"],
  "columns": [ ... ]
}
```

| Field | Default | Description |
|-------|---------|-------------|
| `table` | *(required)* | Target table name |
| `schema` | `"public"` | Target schema |
| `onConflict` | from `defaults` | Per-target conflict mode override |
| `conflictKey` | from `defaults` | Per-target conflict key override |
| `parentRef` | — | Name of a preceding target table. Emits a subquery FK resolved via `legacy_sp_id`. |
| `fkColumn` | — | Column name in this table that holds the parent FK |
| `skipIfAllNull` | — | Skip the row for this target if all listed source columns are empty |
| `expandFrom` | — | Multi-value expansion (see below) |

**`parentRef` / `fkColumn` — splitting one row into multiple tables**

When a target has `parentRef` set, the tool automatically emits a subquery that resolves the parent's `id` from `legacy_sp_id`:

```json
{
  "table": "client_address",
  "parentRef": "client",
  "fkColumn": "client_id",
  "skipIfAllNull": ["Street", "City"],
  "columns": [
    { "source": "Street", "target": "street", "type": "text" },
    { "source": "City",   "target": "city",   "type": "text" }
  ]
}
```

Emits:

```sql
INSERT INTO "public"."client_address" ("client_id", "street", "city")
VALUES (
  (SELECT id FROM "public"."client" WHERE "legacy_sp_id" = 1 LIMIT 1),
  'Main Street',
  'Bratislava'
);
```

**`expandFrom` — multi-choice junction tables**

Expands a semicolon-delimited column into one row per value. Use `"$expanded"` as the source for the expanded value.

```json
{
  "table": "client_tag",
  "parentRef": "client",
  "fkColumn": "client_id",
  "expandFrom": { "source": "Tags", "split": ";" },
  "columns": [
    { "source": "$expanded", "target": "tag", "type": "text" }
  ]
}
```

A row with `Tags = "VIP;Premium"` produces two rows in `client_tag`.

---

### `columns`

```json
{
  "source": "Title",
  "target": "name",
  "type": "text",
  "required": true,
  "transforms": ["trim", "case:title"],
  "maxLength": 200
}
```

| Field | Description |
|-------|-------------|
| `source` | Source column header. Use `null` with `constant: true` for literal values. Use `"$expanded"` inside an `expandFrom` target. |
| `target` | Target column name in PostgreSQL |
| `type` | See [Column types](#column-types) |
| `required` | Reject the row if this column is empty |
| `nullIfEmpty` | Write `NULL` if the value is empty after transforms |
| `maxLength` | Reject the row if the value exceeds this length |
| `regex` | Reject the row if the value does not match this pattern |
| `transforms` | Override the default `stringTransforms` for this column |
| `enumValues` | Allowed values for `type: "enum"` |
| `lookupTable` | Target table for `type: "lookup"` |
| `lookupColumn` | Column to match in the lookup table |
| `lookupSchema` | Schema of the lookup table (default `"public"`) |
| `lookupValueType` | Type of the lookup value: `"long"`, `"int"`, or `"text"` (default). Set to `"long"` when matching a `bigint` column. |
| `sharepoint` | SP value extraction mode (see [SharePoint quirks](#sharepoint-quirks)) |
| `constant` | If `true`, use `constantValue` instead of reading a source column |
| `constantValue` | Literal value to insert (used with `constant: true`) |

---

## Column types

| Type | PostgreSQL | Notes |
|------|-----------|-------|
| `text` | `text` / `varchar` | String. Transforms applied. |
| `int` | `integer` | Parsed with the profile culture |
| `long` | `bigint` | Parsed with the profile culture |
| `decimal` | `numeric` | Supports comma decimals and `€` stripping (sk-SK) |
| `bool` | `boolean` | Accepts `yes/no`, `true/false`, `1/0`, `áno/nie` |
| `date` | `date` | Parsed with the profile culture |
| `timestamp` / `timestamptz` | `timestamptz` | Parsed with the profile culture, cast with `::timestamptz` |
| `enum` | `text` / custom enum | Value must be in `enumValues`; case-insensitive match |
| `lookup` | FK column | Emits `(SELECT id FROM table WHERE column = value LIMIT 1)` |

---

## String transforms

Transforms are applied in the order listed. The default set is configured in `defaults.stringTransforms` and can be overridden per column.

| Name | What it does |
|------|-------------|
| `trim` | Remove leading and trailing whitespace |
| `collapseWhitespace` | Replace runs of whitespace with a single space |
| `normalizeUnicode` | NFC normalization |
| `stripControlChars` | Remove ASCII control characters (0x00–0x1F except tab/newline) |
| `stripZeroWidth` | Remove zero-width and invisible Unicode characters |
| `stripHtml` | Extract inner text using HtmlAgilityPack (removes all tags) |
| `decodeHtmlEntities` | Decode `&amp;`, `&lt;`, `&#39;`, etc. |
| `smartQuotesToAscii` | Replace curly quotes with straight ASCII quotes |
| `case:upper` | Convert to UPPERCASE |
| `case:lower` | Convert to lowercase |
| `case:title` | Convert to Title Case |
| `case:sentence` | Convert to Sentence case |

---

## SharePoint quirks

Set the `sharepoint` field on a column to pre-process SharePoint-encoded values before the rest of the pipeline runs.

| Value | Input example | What is extracted |
|-------|--------------|-------------------|
| `personDisplayName` | `Jane Doe;#42` | `Jane Doe` |
| `personId` | `Jane Doe;#42` | `42` |
| `lookupDisplay` | `42;#Acme Corp` | `Acme Corp` |
| `lookupId` | `42;#Acme Corp` | `42` |

```json
{ "source": "Manager", "target": "manager_name", "type": "text", "sharepoint": "personDisplayName" }
{ "source": "Client",  "target": "client_id",    "type": "lookup", "sharepoint": "lookupId",
  "lookupTable": "client", "lookupColumn": "legacy_sp_id", "lookupValueType": "long" }
```

**Multi-choice columns** (semicolon-separated values like `"VIP;Premium;New"`) are handled via `expandFrom` — see the [targets](#targets) section.

**Boolean columns** accept all of: `Yes` / `No`, `True` / `False`, `1` / `0`, `y` / `n`, `áno` / `nie`.

**System columns** (`ContentTypeId`, `Edit`, `Item Type`, `Path`, `_x0020_`-encoded names, and others) are automatically ignored during pre-flight when `skipSystemColumns: true`.

---

## Conflict handling

Set `onConflict` at the `defaults` level or override per target.

| Value | SQL emitted |
|-------|-------------|
| `doNothing` | `ON CONFLICT (...) DO NOTHING` |
| `doUpdate` | `ON CONFLICT (...) DO UPDATE SET col = EXCLUDED.col, ...` (all non-key columns) |
| `fail` | No `ON CONFLICT` clause — the statement errors on a duplicate |

`conflictKey` lists the column(s) for the `ON CONFLICT (...)` clause. If any key column is not present in the INSERT target, the clause is omitted.

Re-running with `doNothing` is safe — rows that already exist are silently skipped, making every run idempotent.

---

## Outputs

### SQL files (`NNN_<table>.sql`)

```sql
BEGIN;

-- rows 1..500 from Clients.csv
INSERT INTO "public"."client" ("name", "email", "legacy_sp_id")
VALUES
  ('Ján Novák', 'jan@example.com', 1),
  ('Mária Kováčová', 'maria@example.com', 2)
ON CONFLICT ("legacy_sp_id") DO NOTHING;

COMMIT;
```

All identifiers are double-quoted. All string literals use `E'...'` syntax with proper escaping. No raw data is ever concatenated into SQL.

### `migration_report.json`

```json
{
  "StartedAt": "2024-03-01T10:00:00Z",
  "CompletedAt": "2024-03-01T10:00:02Z",
  "Profile": "profiles/clients.json",
  "Input": "exports/Clients.csv",
  "RowsRead": 120,
  "Targets": [
    { "Table": "client",      "RowsIn": 120, "RowsOut": 117, "RowsRejected": 3, "RowsSkipped": 0 },
    { "Table": "client_tag",  "RowsIn": 120, "RowsOut": 89,  "RowsRejected": 0, "RowsSkipped": 31 }
  ],
  "Warnings": [ "Input column 'Modified' is not mapped by any target" ],
  "Duplicates": [ { "Key": "jan@example.com", "LineNumbers": [5, 47] } ]
}
```

### `rejected_rows.csv`

```
line,target,column,reason
3,client,name,Required column 'name' is empty
4,client,email,Value 'not-an-email' does not match regex ^[^@]+@[^@]+$
5,client,type,Value 'Unknown' is not in enum [Individual, Company]
```

Rows with any column error are written here and excluded from all targets. The run continues — only hard errors (unreadable file, invalid profile) abort early.

---

## Cross-list FK pattern

SharePoint Lookup columns export as `"<sp_id>;#<display>"`, e.g. `"1;#Ján Novák"`. To resolve these into PostgreSQL FK ids after migrating the parent list:

1. Run the parent profile first (clients), which stores each SP ID in `legacy_sp_id`.
2. In the child profile (orders), use `sharepoint: "lookupId"` to extract the numeric part, then `type: "lookup"` to emit a subquery.

**`profiles/orders.json` (relevant column)**

```json
{
  "source": "Client",
  "target": "client_id",
  "type": "lookup",
  "sharepoint": "lookupId",
  "lookupTable": "client",
  "lookupColumn": "legacy_sp_id",
  "lookupValueType": "long"
}
```

`lookupValueType: "long"` ensures the emitted literal is unquoted (`= 1` not `= '1'`), which matters when `legacy_sp_id` is a `bigint`.

**Emitted SQL**

```sql
(SELECT id FROM "public"."client" WHERE "legacy_sp_id" = 1 LIMIT 1)
```

**Running multiple lists with `batch`**

```json
{
  "profiles": ["profiles/clients.json", "profiles/orders.json"],
  "out": "./out"
}
```

```
dotnet run -- batch --config batch.json
psql -U postgres -d mydb -f ./out/001_clients/001_client.sql
psql -U postgres -d mydb -f ./out/002_orders/001_order.sql
```

See `samples/` for complete working examples of both profiles and the batch config.

---

## Running tests

```
dotnet test
```

The test suite covers transforms, SharePoint value parsing, type coercion, SQL literal safety, end-to-end single-profile migration, and the cross-list batch FK pattern.
