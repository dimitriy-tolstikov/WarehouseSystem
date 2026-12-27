using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Warehouse.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddWarehouses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Units_Name",
                table: "Units");

            migrationBuilder.DropIndex(
                name: "IX_Shipments_Number",
                table: "Shipments");

            migrationBuilder.DropIndex(
                name: "IX_Resources_Name",
                table: "Resources");

            migrationBuilder.DropIndex(
                name: "IX_Incomes_Number",
                table: "Incomes");

            migrationBuilder.DropIndex(
                name: "IX_Clients_Name",
                table: "Clients");

            migrationBuilder.DropIndex(
                name: "IX_Balances_ResourceId_UnitId",
                table: "Balances");

            migrationBuilder.AddColumn<long>(
                name: "WarehouseId",
                table: "Units",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "WarehouseId",
                table: "Shipments",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "WarehouseId",
                table: "Resources",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "WarehouseId",
                table: "Incomes",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "WarehouseId",
                table: "Clients",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "WarehouseId",
                table: "Balances",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "Warehouses",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OwnerUserId = table.Column<long>(type: "bigint", nullable: false),
                    IsArchive = table.Column<bool>(type: "boolean", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Warehouses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Warehouses_Users_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // Бэкфилл существующих данных: первый пользователь получает склад «Основной склад»,
            // и все существующие записи переносятся на него. На пустой БД (нет пользователей)
            // UPDATE ничего не трогает; первый склад создаст seed администратора / регистрация.
            migrationBuilder.Sql(
                "INSERT INTO \"Warehouses\" (\"OwnerUserId\", \"IsArchive\", \"Name\") " +
                "SELECT \"Id\", false, 'Основной склад' FROM \"Users\" ORDER BY \"Id\" LIMIT 1;");

            foreach (var table in new[] { "Resources", "Units", "Clients", "Incomes", "Shipments", "Balances" })
            {
                migrationBuilder.Sql(
                    $"UPDATE \"{table}\" SET \"WarehouseId\" = (SELECT MIN(\"Id\") FROM \"Warehouses\") " +
                    "WHERE EXISTS (SELECT 1 FROM \"Warehouses\");");
            }

            migrationBuilder.CreateIndex(
                name: "IX_Units_WarehouseId",
                table: "Units",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_Units_WarehouseId_Name",
                table: "Units",
                columns: new[] { "WarehouseId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Shipments_WarehouseId",
                table: "Shipments",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_Shipments_WarehouseId_Number",
                table: "Shipments",
                columns: new[] { "WarehouseId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Resources_WarehouseId",
                table: "Resources",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_Resources_WarehouseId_Name",
                table: "Resources",
                columns: new[] { "WarehouseId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Incomes_WarehouseId",
                table: "Incomes",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_Incomes_WarehouseId_Number",
                table: "Incomes",
                columns: new[] { "WarehouseId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Clients_WarehouseId",
                table: "Clients",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_Clients_WarehouseId_Name",
                table: "Clients",
                columns: new[] { "WarehouseId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Balances_ResourceId",
                table: "Balances",
                column: "ResourceId");

            migrationBuilder.CreateIndex(
                name: "IX_Balances_WarehouseId",
                table: "Balances",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_Balances_WarehouseId_ResourceId_UnitId",
                table: "Balances",
                columns: new[] { "WarehouseId", "ResourceId", "UnitId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Warehouses_OwnerUserId_Name",
                table: "Warehouses",
                columns: new[] { "OwnerUserId", "Name" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Balances_Warehouses_WarehouseId",
                table: "Balances",
                column: "WarehouseId",
                principalTable: "Warehouses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Clients_Warehouses_WarehouseId",
                table: "Clients",
                column: "WarehouseId",
                principalTable: "Warehouses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Incomes_Warehouses_WarehouseId",
                table: "Incomes",
                column: "WarehouseId",
                principalTable: "Warehouses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Resources_Warehouses_WarehouseId",
                table: "Resources",
                column: "WarehouseId",
                principalTable: "Warehouses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Shipments_Warehouses_WarehouseId",
                table: "Shipments",
                column: "WarehouseId",
                principalTable: "Warehouses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Units_Warehouses_WarehouseId",
                table: "Units",
                column: "WarehouseId",
                principalTable: "Warehouses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Balances_Warehouses_WarehouseId",
                table: "Balances");

            migrationBuilder.DropForeignKey(
                name: "FK_Clients_Warehouses_WarehouseId",
                table: "Clients");

            migrationBuilder.DropForeignKey(
                name: "FK_Incomes_Warehouses_WarehouseId",
                table: "Incomes");

            migrationBuilder.DropForeignKey(
                name: "FK_Resources_Warehouses_WarehouseId",
                table: "Resources");

            migrationBuilder.DropForeignKey(
                name: "FK_Shipments_Warehouses_WarehouseId",
                table: "Shipments");

            migrationBuilder.DropForeignKey(
                name: "FK_Units_Warehouses_WarehouseId",
                table: "Units");

            migrationBuilder.DropTable(
                name: "Warehouses");

            migrationBuilder.DropIndex(
                name: "IX_Units_WarehouseId",
                table: "Units");

            migrationBuilder.DropIndex(
                name: "IX_Units_WarehouseId_Name",
                table: "Units");

            migrationBuilder.DropIndex(
                name: "IX_Shipments_WarehouseId",
                table: "Shipments");

            migrationBuilder.DropIndex(
                name: "IX_Shipments_WarehouseId_Number",
                table: "Shipments");

            migrationBuilder.DropIndex(
                name: "IX_Resources_WarehouseId",
                table: "Resources");

            migrationBuilder.DropIndex(
                name: "IX_Resources_WarehouseId_Name",
                table: "Resources");

            migrationBuilder.DropIndex(
                name: "IX_Incomes_WarehouseId",
                table: "Incomes");

            migrationBuilder.DropIndex(
                name: "IX_Incomes_WarehouseId_Number",
                table: "Incomes");

            migrationBuilder.DropIndex(
                name: "IX_Clients_WarehouseId",
                table: "Clients");

            migrationBuilder.DropIndex(
                name: "IX_Clients_WarehouseId_Name",
                table: "Clients");

            migrationBuilder.DropIndex(
                name: "IX_Balances_ResourceId",
                table: "Balances");

            migrationBuilder.DropIndex(
                name: "IX_Balances_WarehouseId",
                table: "Balances");

            migrationBuilder.DropIndex(
                name: "IX_Balances_WarehouseId_ResourceId_UnitId",
                table: "Balances");

            migrationBuilder.DropColumn(
                name: "WarehouseId",
                table: "Units");

            migrationBuilder.DropColumn(
                name: "WarehouseId",
                table: "Shipments");

            migrationBuilder.DropColumn(
                name: "WarehouseId",
                table: "Resources");

            migrationBuilder.DropColumn(
                name: "WarehouseId",
                table: "Incomes");

            migrationBuilder.DropColumn(
                name: "WarehouseId",
                table: "Clients");

            migrationBuilder.DropColumn(
                name: "WarehouseId",
                table: "Balances");

            migrationBuilder.CreateIndex(
                name: "IX_Units_Name",
                table: "Units",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Shipments_Number",
                table: "Shipments",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Resources_Name",
                table: "Resources",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Incomes_Number",
                table: "Incomes",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Clients_Name",
                table: "Clients",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Balances_ResourceId_UnitId",
                table: "Balances",
                columns: new[] { "ResourceId", "UnitId" },
                unique: true);
        }
    }
}
