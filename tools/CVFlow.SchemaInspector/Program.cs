using System.Text.Json;

namespace CVFlow.SchemaInspector;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        try
        {
            if (args.Length == 1 && args[0] == "--q0-approved-cvflow-test")
            {
                var q0 = await CatalogInspector.InspectApprovedTestQ0Async();
                Write(q0);
                return q0.Status switch
                {
                    "Q0 IDENTITY OBSERVED" => 0,
                    "EXPECTATION MISMATCH" => 2,
                    "UNVERIFIED" => 3,
                    "EXECUTION FAILED" => 4,
                    "CLEANUP UNVERIFIED" => 5,
                    _ => 4
                };
            }

            if (args.Length == 1 && args[0] == "--q1-q5-approved-cvflow-test")
            {
                var catalog = await CatalogInspector.InspectApprovedTestQ1ToQ5Async();
                Write(catalog);
                return catalog.Status switch
                {
                    "Q1-Q5 CATALOG OBSERVED — SCHEMA STILL UNVERIFIED" => 0,
                    "EXPECTATION MISMATCH" => 2,
                    "UNVERIFIED" => 3,
                    "EXECUTION FAILED" => 4,
                    "CLEANUP UNVERIFIED" => 5,
                    _ => 4
                };
            }

            if (args.Length == 1 && args[0] == "--q4-trigger-details-approved-cvflow-test")
            {
                var triggerDetails = await CatalogInspector.InspectApprovedTestQ4ConstraintDetailsAsync();
                Write(triggerDetails);
                return triggerDetails.Status switch
                {
                    "Q4 CONSTRAINT METADATA OBSERVED — REVIEW REQUIRED" => 0,
                    "EXPECTATION MISMATCH" => 2,
                    "UNVERIFIED" => 3,
                    "EXECUTION FAILED" => 4,
                    "CLEANUP UNVERIFIED" => 5,
                    _ => 4
                };
            }

            if (args.Length == 1 && args[0] == "--q1i-approved-cvflow-test")
            {
                var inheritance = await CatalogInspector.InspectApprovedTestQ1IAsync();
                Write(inheritance);
                return inheritance.Status switch
                {
                    "Q1-I CATALOG OBSERVED — SCHEMA STILL UNVERIFIED" => 0,
                    "EXPECTATION MISMATCH" => 2,
                    "UNVERIFIED" => 3,
                    "EXECUTION FAILED" => 4,
                    "CLEANUP UNVERIFIED" => 5,
                    _ => 4
                };
            }

            if (args.Length == 1 && args[0] == "--id-default-approved-cvflow-test")
            {
                var defaultMetadata = await CatalogInspector.InspectApprovedTestIdDefaultAsync();
                Write(defaultMetadata);
                return defaultMetadata.Status switch
                {
                    "Q3 ID DEFAULT OBSERVED — SCHEMA STILL UNVERIFIED" => 0,
                    "EXPECTATION MISMATCH" => 2,
                    "UNVERIFIED" => 3,
                    "EXECUTION FAILED" => 4,
                    "CLEANUP UNVERIFIED" => 5,
                    _ => 4
                };
            }

            var target = TargetSettings.Parse(args);
            var result = await CatalogInspector.InspectAsync(target);
            Write(result);
            return result.Status switch
            {
                "EXPECTATION MISMATCH" => 2,
                "UNVERIFIED" => 3,
                "EXECUTION FAILED" => 4,
                "CLEANUP UNVERIFIED" => 5,
                _ => 4
            };
        }
        catch (InvalidTargetException)
        {
            Write(new { Status = "EXPECTATION MISMATCH", Category = "EXPLICIT_TARGET_SETTINGS_REQUIRED",
                Required = "--database --major --schema --login-role --effective-role --evaluated-role",
                Cleanup = "NO_CONNECTION_CREATED", SchemaCompatibility = "UNVERIFIED",
                ApplicationEfCoreEquivalence = "UNVERIFIED", ApplicationAuthorization = "UNVERIFIED",
                InheritanceCoverage = "UNVERIFIED" });
            return 2;
        }
        catch (UnverifiedException failure)
        {
            Write(new { Status = "UNVERIFIED", failure.Category, Cleanup = "NO_CONNECTION_CREATED",
                SchemaCompatibility = "UNVERIFIED", ApplicationEfCoreEquivalence = "UNVERIFIED",
                ApplicationAuthorization = "UNVERIFIED", InheritanceCoverage = "UNVERIFIED" });
            return 3;
        }
        catch
        {
            // No exception messages, arguments, SQL, stack traces or connection strings.
            Write(new { Status = "EXECUTION FAILED", Category = "UNCLASSIFIED_FAILURE",
                Cleanup = "CLEANUP UNVERIFIED", SchemaCompatibility = "UNVERIFIED",
                ApplicationEfCoreEquivalence = "UNVERIFIED", ApplicationAuthorization = "UNVERIFIED",
                InheritanceCoverage = "UNVERIFIED" });
            return 4;
        }
    }

    private static void Write(object value) => Console.WriteLine(JsonSerializer.Serialize(value));
}
