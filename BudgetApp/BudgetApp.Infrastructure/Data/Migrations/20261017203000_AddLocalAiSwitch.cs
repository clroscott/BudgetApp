using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BudgetApp.Infrastructure.Data.Migrations;

public partial class AddLocalAiSwitch : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(name: "AiEnabled", table: "ApplicationAdministrationState", type: "bit", nullable: true);
        migrationBuilder.AddColumn<string>(name: "AiSettingsVersion", table: "ApplicationAdministrationState", type: "nvarchar(32)", maxLength: 32, nullable: false, defaultValue: "initial");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "AiEnabled", table: "ApplicationAdministrationState");
        migrationBuilder.DropColumn(name: "AiSettingsVersion", table: "ApplicationAdministrationState");
    }
}
