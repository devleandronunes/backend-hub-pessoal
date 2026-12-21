using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HubPessoal.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddOccurrences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Occurrences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    RoutineItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    EndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    IsCancelled = table.Column<bool>(type: "boolean", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    TaskId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Occurrences", x => x.Id);
                    table.CheckConstraint("CK_Occurrences_OneOff", "\"RoutineItemId\" IS NOT NULL OR (\"Name\" IS NOT NULL AND \"StartTime\" IS NOT NULL AND \"EndTime\" IS NOT NULL AND \"Kind\" IS NOT NULL)");
                    table.CheckConstraint("CK_Occurrences_Times", "\"StartTime\" IS NULL OR \"EndTime\" IS NULL OR \"StartTime\" < \"EndTime\"");
                    table.ForeignKey(
                        name: "FK_Occurrences_RoutineItems_RoutineItemId",
                        column: x => x.RoutineItemId,
                        principalTable: "RoutineItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Occurrences_Tasks_TaskId",
                        column: x => x.TaskId,
                        principalTable: "Tasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "OccurrenceActivities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OccurrenceId = table.Column<Guid>(type: "uuid", nullable: false),
                    TemplateId = table.Column<Guid>(type: "uuid", nullable: true),
                    Title = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    IsDone = table.Column<bool>(type: "boolean", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OccurrenceActivities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OccurrenceActivities_Occurrences_OccurrenceId",
                        column: x => x.OccurrenceId,
                        principalTable: "Occurrences",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OccurrenceActivities_OccurrenceId",
                table: "OccurrenceActivities",
                column: "OccurrenceId");

            migrationBuilder.CreateIndex(
                name: "IX_Occurrences_Date",
                table: "Occurrences",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_Occurrences_RoutineItemId_Date",
                table: "Occurrences",
                columns: new[] { "RoutineItemId", "Date" },
                unique: true,
                filter: "\"RoutineItemId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Occurrences_TaskId",
                table: "Occurrences",
                column: "TaskId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OccurrenceActivities");

            migrationBuilder.DropTable(
                name: "Occurrences");
        }
    }
}
