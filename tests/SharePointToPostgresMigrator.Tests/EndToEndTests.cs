using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace SharePointToPostgresMigrator.Tests;

public class EndToEndTests
{
    [Fact]
    public void Full_pipeline_produces_expected_sql_and_reports()
    {
        var tmp = Path.Combine(Path.GetTempPath(), "sp2pg_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        try
        {
            var csvPath = Path.Combine(tmp, "clients.csv");
            File.WriteAllText(csvPath,
                "ID,Title,Email,Notes,Created,ClientType,Manager,Tags\n" +
                "1,john doe,JOHN@X.com,<p>hi <b>there</b></p>,2024-01-15,Individual,42;#Anna Nováková,A;B\n" +
                "2,JANE,jane@x.com,,2024-02-01,Company,1;#Boss,X\n" +
                "3,,no@x.com,no name,2024-03-01,Individual,,\n" +              // rejected: required Title empty
                "4,Bob,not-an-email,desc,2024-04-01,Individual,99;#Mgr,\n" +    // rejected: bad email regex
                "5,Alice,alice@x.com,,2024-05-01,Unknown,1;#Mgr,\n"             // rejected: bad enum
            );

            var profilePath = Path.Combine(tmp, "profile.json");
            File.WriteAllText(profilePath, """
            {
              "source": { "file": "clients.csv", "format": "csv", "culture": "sk-SK" },
              "defaults": {
                "stringTransforms": ["trim", "collapseWhitespace"],
                "emptyStringAsNull": true,
                "onConflict": "doNothing",
                "conflictKey": ["legacy_sp_id"],
                "batchSize": 100
              },
              "targets": [
                {
                  "table": "client",
                  "schema": "public",
                  "columns": [
                    { "source": "Title",      "target": "name",             "type": "text", "required": true, "transforms": ["trim","case:title"] },
                    { "source": "Email",      "target": "email",            "type": "text", "transforms": ["trim","case:lower"], "regex": "^[^@]+@[^@]+$" },
                    { "source": "Notes",      "target": "notes",            "type": "text", "transforms": ["stripHtml","decodeHtmlEntities"], "nullIfEmpty": true },
                    { "source": "Created",    "target": "created_at",       "type": "timestamptz" },
                    { "source": "ClientType", "target": "type",             "type": "enum", "enumValues": ["Individual","Company"] },
                    { "source": "Manager",    "target": "manager",          "type": "text", "sharepoint": "personDisplayName" },
                    { "source": "Id",         "target": "legacy_sp_id",     "type": "long" },
                    { "source": null,         "target": "is_active",        "type": "bool", "constant": true, "constantValue": "true" }
                  ]
                },
                {
                  "table": "client_tag",
                  "parentRef": "client",
                  "fkColumn": "client_id",
                  "expandFrom": { "source": "Tags", "split": ";" },
                  "columns": [
                    { "source": "$expanded", "target": "tag", "type": "text" }
                  ]
                }
              ]
            }
            """);

            var outDir = Path.Combine(tmp, "out");
            var runner = new MigrationRunner();
            var exit = runner.Run(new MigrationRunner.Options(profilePath, null, outDir, null, false, false));
            exit.Should().Be(0);

            var clientSql = File.ReadAllText(Path.Combine(outDir, "001_client.sql"));
            clientSql.Should().Contain("BEGIN;");
            clientSql.Should().Contain("INSERT INTO \"public\".\"client\"");
            clientSql.Should().Contain("'John Doe'");           // case:title applied
            clientSql.Should().Contain("'john@x.com'");         // case:lower
            clientSql.Should().Contain("Anna Nováková");        // person display name extracted
            clientSql.Should().Contain("'hi there'");           // html stripped
            clientSql.Should().Contain("ON CONFLICT (\"legacy_sp_id\") DO NOTHING");
            clientSql.Should().Contain("COMMIT;");
            clientSql.Should().NotContain(",,, "); // no malformed values

            var tagSql = File.ReadAllText(Path.Combine(outDir, "002_client_tag.sql"));
            tagSql.Should().Contain("SELECT id FROM \"public\".\"client\" WHERE \"legacy_sp_id\" = 1");
            tagSql.Should().Contain("'A'");
            tagSql.Should().Contain("'B'");

            var rejected = File.ReadAllText(Path.Combine(outDir, "rejected_rows.csv"));
            rejected.Should().Contain("Required column 'name' is empty");
            rejected.Should().Contain("does not match regex");
            rejected.Should().Contain("is not in enum");

            var report = File.ReadAllText(Path.Combine(outDir, "migration_report.json"));
            report.Should().Contain("\"RowsRead\": 5");
        }
        finally
        {
            try { Directory.Delete(tmp, true); } catch { }
        }
    }

    [Fact]
    public void Cross_list_lookup_emits_typed_bigint_subquery()
    {
        var tmp = Path.Combine(Path.GetTempPath(), "sp2pg_batch_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        try
        {
            // clients CSV + profile
            var clientsCsv = Path.Combine(tmp, "clients.csv");
            File.WriteAllText(clientsCsv,
                "ID,Title,Email\n" +
                "1,Ján Novák,jan@x.com\n" +
                "2,Mária Kováčová,maria@x.com\n");

            var clientsProfile = Path.Combine(tmp, "clients.json");
            File.WriteAllText(clientsProfile, """
            {
              "source": { "file": "clients.csv", "format": "csv", "culture": "sk-SK" },
              "defaults": { "stringTransforms": ["trim"], "emptyStringAsNull": true, "onConflict": "doNothing", "conflictKey": ["legacy_sp_id"], "batchSize": 100 },
              "targets": [
                {
                  "table": "client", "schema": "public",
                  "columns": [
                    { "source": "Title", "target": "name",         "type": "text", "required": true },
                    { "source": "Email", "target": "email",        "type": "text" },
                    { "source": "Id",    "target": "legacy_sp_id", "type": "long" }
                  ]
                }
              ]
            }
            """);

            // orders CSV + profile (Client column uses SP lookup format "id;#display")
            var ordersCsv = Path.Combine(tmp, "orders.csv");
            File.WriteAllText(ordersCsv,
                "ID,Title,Amount,Client\n" +
                "101,Order A,500.00,1;#Ján Novák\n" +
                "102,Order B,200.00,2;#Mária Kováčová\n" +
                "103,,100.00,1;#Ján Novák\n");   // rejected: Title required

            var ordersProfile = Path.Combine(tmp, "orders.json");
            File.WriteAllText(ordersProfile, """
            {
              "source": { "file": "orders.csv", "format": "csv", "culture": "sk-SK" },
              "defaults": { "stringTransforms": ["trim"], "emptyStringAsNull": true, "onConflict": "doNothing", "conflictKey": ["legacy_sp_id"], "batchSize": 100 },
              "targets": [
                {
                  "table": "order", "schema": "public",
                  "columns": [
                    { "source": "Title",  "target": "title",       "type": "text",    "required": true },
                    { "source": "Amount", "target": "amount",      "type": "decimal" },
                    {
                      "source": "Client", "target": "client_id",  "type": "lookup",
                      "sharepoint": "lookupId",
                      "lookupTable": "client", "lookupColumn": "legacy_sp_id", "lookupValueType": "long"
                    },
                    { "source": "Id",     "target": "legacy_sp_id", "type": "long" }
                  ]
                }
              ]
            }
            """);

            // batch config
            var batchConfig = Path.Combine(tmp, "batch.json");
            File.WriteAllText(batchConfig, $$"""
            {
              "profiles": ["{{clientsProfile.Replace("\\", "\\\\")}}", "{{ordersProfile.Replace("\\", "\\\\")}}"],
              "out": "{{Path.Combine(tmp, "out").Replace("\\", "\\\\")}}"
            }
            """);

            var outDir = Path.Combine(tmp, "out");
            var runner = new BatchRunner();
            var exit = runner.Run(new BatchRunner.Options(batchConfig, outDir, false, false, false));
            exit.Should().Be(0);

            // orders SQL must use unquoted integer in subquery
            var orderSqlDir = Directory.GetDirectories(outDir).First(d => d.Contains("orders"));
            var orderSql = File.ReadAllText(Directory.GetFiles(orderSqlDir, "001_order.sql").Single());
            orderSql.Should().Contain("INSERT INTO \"public\".\"order\"");
            orderSql.Should().Contain("WHERE \"legacy_sp_id\" = 1 LIMIT 1");   // unquoted bigint
            orderSql.Should().Contain("WHERE \"legacy_sp_id\" = 2 LIMIT 1");
            orderSql.Should().NotContain("WHERE \"legacy_sp_id\" = '1'");       // must NOT be quoted

            // rejected rows from both profiles are merged
            var mergedRejected = File.ReadAllText(Path.Combine(outDir, "all_rejected_rows.csv"));
            mergedRejected.Should().Contain("orders");
            mergedRejected.Should().Contain("Required column 'title' is empty");

            // batch report exists
            File.Exists(Path.Combine(outDir, "batch_report.json")).Should().BeTrue();
        }
        finally
        {
            try { Directory.Delete(tmp, true); } catch { }
        }
    }
}
