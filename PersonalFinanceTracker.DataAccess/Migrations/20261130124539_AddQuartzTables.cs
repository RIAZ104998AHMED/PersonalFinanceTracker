using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PersonalFinanceTracker.DataAccess.Migrations
{
    public partial class AddQuartzTables : Migration
    {
        protected override void Up(
            MigrationBuilder migrationBuilder)
        {
            var assembly =
                typeof(AddQuartzTables).Assembly;

            const string resourceName =
                "PersonalFinanceTracker.DataAccess.Sql.Quartz.tables_postgres.sql";

            using var stream =
                assembly.GetManifestResourceStream(
                    resourceName)
                ?? throw new InvalidOperationException(
                    $"Embedded resource '{resourceName}' was not found.");

            using var reader =
                new StreamReader(stream);

            var sql =
                reader.ReadToEnd();

            migrationBuilder.Sql(sql);
        }

        protected override void Down(
            MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP TABLE IF EXISTS qrtz_fired_triggers CASCADE;
                DROP TABLE IF EXISTS qrtz_paused_trigger_grps CASCADE;
                DROP TABLE IF EXISTS qrtz_paused_job_grps CASCADE;
                DROP TABLE IF EXISTS qrtz_scheduler_state CASCADE;
                DROP TABLE IF EXISTS qrtz_locks CASCADE;
                DROP TABLE IF EXISTS qrtz_simprop_triggers CASCADE;
                DROP TABLE IF EXISTS qrtz_simple_triggers CASCADE;
                DROP TABLE IF EXISTS qrtz_cron_triggers CASCADE;
                DROP TABLE IF EXISTS qrtz_blob_triggers CASCADE;
                DROP TABLE IF EXISTS qrtz_triggers CASCADE;
                DROP TABLE IF EXISTS qrtz_job_details CASCADE;
                DROP TABLE IF EXISTS qrtz_calendars CASCADE;
                DROP TABLE IF EXISTS qrtz_execution_history CASCADE;
                DROP TABLE IF EXISTS qrtz_misfire_history CASCADE;
                DROP TABLE IF EXISTS qrtz_job_status CASCADE;
                """);
        }
    }
}