using System;
using System.Threading.Tasks;
using Xunit;
using Npgsql;
using CVFlow.Infrastructure.Tests.Persistence;

namespace CVFlow.Infrastructure.Tests.Persistence;

[Collection("PostgreSQL Integration")]
public class HardFilterMigrationTests
{
    [Fact]
    public async Task Migration_ConvertsBooleanToVarchar_Correctly()
    {
        // Arrange: Create a temporary table that mimics the old schema
        await using var conn = await TestConnectionHelper.SharedDataSource.OpenConnectionAsync();
        
        var createSql = @"
            CREATE TEMP TABLE temp_candidate_screening_results (
                id UUID PRIMARY KEY,
                overall_score NUMERIC(5,2) NOT NULL DEFAULT 0.00 CHECK (overall_score >= 0 AND overall_score <= 100),
                hard_requirement_result BOOLEAN NOT NULL DEFAULT TRUE
            );
        ";
        await using (var cmd = new NpgsqlCommand(createSql, conn))
        {
            await cmd.ExecuteNonQueryAsync();
        }

        // Insert old data (TRUE and FALSE and valid scores)
        var idTrue = Guid.NewGuid();
        var idFalse = Guid.NewGuid();
        
        var insertSql = @"
            INSERT INTO temp_candidate_screening_results (id, overall_score, hard_requirement_result) 
            VALUES 
                (@idTrue, 50.5, true),
                (@idFalse, 80.0, false);
        ";
        await using (var cmd = new NpgsqlCommand(insertSql, conn))
        {
            cmd.Parameters.AddWithValue("idTrue", idTrue);
            cmd.Parameters.AddWithValue("idFalse", idFalse);
            await cmd.ExecuteNonQueryAsync();
        }

        // Act: Apply the migration logic to the temporary table
        var migrationSql = @"
            -- Drop default first
            ALTER TABLE temp_candidate_screening_results
            ALTER COLUMN overall_score DROP DEFAULT,
            ALTER COLUMN overall_score DROP NOT NULL;

            ALTER TABLE temp_candidate_screening_results
            ALTER COLUMN hard_requirement_result DROP DEFAULT;

            ALTER TABLE temp_candidate_screening_results
            ALTER COLUMN hard_requirement_result TYPE VARCHAR(20)
            USING CASE
                WHEN hard_requirement_result = true THEN 'PASS'
                WHEN hard_requirement_result = false THEN 'FAIL'
            END;

            ALTER TABLE temp_candidate_screening_results
            ADD CONSTRAINT temp_chk_hard_result 
            CHECK (hard_requirement_result IN ('PASS', 'FAIL', 'UNKNOWN'));
        ";
        await using (var cmd = new NpgsqlCommand(migrationSql, conn))
        {
            await cmd.ExecuteNonQueryAsync();
        }

        // Assert: Data was correctly migrated
        var selectSql = "SELECT id, overall_score, hard_requirement_result FROM temp_candidate_screening_results ORDER BY overall_score ASC";
        await using (var cmd = new NpgsqlCommand(selectSql, conn))
        await using (var reader = await cmd.ExecuteReaderAsync())
        {
            // Row 1: idTrue, 50.5, true -> PASS
            Assert.True(await reader.ReadAsync());
            Assert.Equal(idTrue, reader.GetGuid(0));
            Assert.Equal(50.5m, reader.GetDecimal(1));
            Assert.Equal("PASS", reader.GetString(2));

            // Row 2: idFalse, 80.0, false -> FAIL
            Assert.True(await reader.ReadAsync());
            Assert.Equal(idFalse, reader.GetGuid(0));
            Assert.Equal(80.0m, reader.GetDecimal(1));
            Assert.Equal("FAIL", reader.GetString(2));
            
            Assert.False(await reader.ReadAsync());
        }

        // Test insertion of UNKNOWN and NULL score
        var idUnknown = Guid.NewGuid();
        var insertUnknownSql = @"
            INSERT INTO temp_candidate_screening_results (id, overall_score, hard_requirement_result) 
            VALUES (@idUnknown, NULL, 'UNKNOWN');
        ";
        await using (var cmd = new NpgsqlCommand(insertUnknownSql, conn))
        {
            cmd.Parameters.AddWithValue("idUnknown", idUnknown);
            await cmd.ExecuteNonQueryAsync();
        }

        // Test constraint rejects invalid strings
        var insertInvalidSql = @"
            INSERT INTO temp_candidate_screening_results (id, overall_score, hard_requirement_result) 
            VALUES (gen_random_uuid(), NULL, 'INVALID');
        ";
        await using (var cmd = new NpgsqlCommand(insertInvalidSql, conn))
        {
            await Assert.ThrowsAsync<PostgresException>(async () => await cmd.ExecuteNonQueryAsync());
        }
    }

    [Fact]
    public async Task Migration_AddsEvaluationRule_ToJobRequirements()
    {
        // Arrange: Create a temporary table that mimics the old schema
        await using var conn = await TestConnectionHelper.SharedDataSource.OpenConnectionAsync();
        
        var createSql = @"
            CREATE TEMP TABLE temp_job_requirements (
                id UUID PRIMARY KEY,
                category VARCHAR(100) NOT NULL,
                requirement TEXT NOT NULL,
                is_hard_requirement BOOLEAN NOT NULL DEFAULT FALSE
            );
        ";
        await using (var cmd = new NpgsqlCommand(createSql, conn))
        {
            await cmd.ExecuteNonQueryAsync();
        }

        // Insert old data
        var idExisting = Guid.NewGuid();
        var insertSql = @"
            INSERT INTO temp_job_requirements (id, category, requirement, is_hard_requirement) 
            VALUES (@idExisting, 'Skills', 'C#', true);
        ";
        await using (var cmd = new NpgsqlCommand(insertSql, conn))
        {
            cmd.Parameters.AddWithValue("idExisting", idExisting);
            await cmd.ExecuteNonQueryAsync();
        }

        // Act: Apply migration
        var migrationSql = @"
            ALTER TABLE temp_job_requirements
            ADD COLUMN evaluation_rule JSONB NULL;
        ";
        await using (var cmd = new NpgsqlCommand(migrationSql, conn))
        {
            await cmd.ExecuteNonQueryAsync();
        }

        // Assert: Existing data preserved and evaluation_rule is NULL
        var selectSql = "SELECT category, evaluation_rule FROM temp_job_requirements WHERE id = @id";
        await using (var cmd = new NpgsqlCommand(selectSql, conn))
        {
            cmd.Parameters.AddWithValue("id", idExisting);
            await using var reader = await cmd.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("Skills", reader.GetString(0));
            Assert.True(reader.IsDBNull(1)); // evaluation_rule is NULL
        }

        // Test insertion of JSONB
        var idNew = Guid.NewGuid();
        var jsonb = "{\"type\": \"required_skill\", \"operator\": \"equals_normalized\", \"value\": \"C#\"}";
        var insertNewSql = @"
            INSERT INTO temp_job_requirements (id, category, requirement, is_hard_requirement, evaluation_rule) 
            VALUES (@idNew, 'Skills', 'C#', true, @jsonb::jsonb);
        ";
        await using (var cmd = new NpgsqlCommand(insertNewSql, conn))
        {
            cmd.Parameters.AddWithValue("idNew", idNew);
            cmd.Parameters.AddWithValue("jsonb", jsonb);
            await cmd.ExecuteNonQueryAsync();
        }

        // Read back JSONB
        var selectNewSql = "SELECT evaluation_rule FROM temp_job_requirements WHERE id = @id";
        await using (var cmd = new NpgsqlCommand(selectNewSql, conn))
        {
            cmd.Parameters.AddWithValue("id", idNew);
            await using var reader = await cmd.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            
            var returnedJson = reader.GetString(0);
            using var doc = System.Text.Json.JsonDocument.Parse(returnedJson);
            Assert.Equal("required_skill", doc.RootElement.GetProperty("type").GetString());
            Assert.Equal("equals_normalized", doc.RootElement.GetProperty("operator").GetString());
            Assert.Equal("C#", doc.RootElement.GetProperty("value").GetString());
        }
    }
}
