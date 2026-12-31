using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Certus.Api.Shared.Migraciones
{
    /// <inheritdoc />
    public partial class Horarios : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cambios_horario",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    id_empleado = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    entrada = table.Column<TimeOnly>(type: "time(0)", precision: 0, nullable: true),
                    salida = table.Column<TimeOnly>(type: "time(0)", precision: 0, nullable: true),
                    minutos_descanso = table.Column<int>(type: "int", nullable: true),
                    descanso_cuenta = table.Column<bool>(type: "bit", nullable: true),
                    motivo = table.Column<string>(type: "varchar(255)", unicode: false, maxLength: 255, nullable: false),
                    id_autor = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cambios_horario", x => x.id);
                    table.ForeignKey(
                        name: "FK_cambios_horario_empleados_id_autor",
                        column: x => x.id_autor,
                        principalTable: "empleados",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_cambios_horario_empleados_id_empleado",
                        column: x => x.id_empleado,
                        principalTable: "empleados",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "horarios",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    nombre = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    activo = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_horarios", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "asignaciones_horario",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    id_empleado = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    id_horario = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    desde = table.Column<DateOnly>(type: "date", nullable: false),
                    hasta = table.Column<DateOnly>(type: "date", nullable: true),
                    motivo = table.Column<string>(type: "varchar(255)", unicode: false, maxLength: 255, nullable: false),
                    acuerdo = table.Column<string>(type: "varchar(255)", unicode: false, maxLength: 255, nullable: true),
                    id_autor = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    creada_en = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_asignaciones_horario", x => x.id);
                    table.ForeignKey(
                        name: "FK_asignaciones_horario_empleados_id_autor",
                        column: x => x.id_autor,
                        principalTable: "empleados",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_asignaciones_horario_empleados_id_empleado",
                        column: x => x.id_empleado,
                        principalTable: "empleados",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_asignaciones_horario_horarios_id_horario",
                        column: x => x.id_horario,
                        principalTable: "horarios",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "horario_dias",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    id_horario = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    desde = table.Column<DateOnly>(type: "date", nullable: false),
                    dia_semana = table.Column<int>(type: "int", nullable: false),
                    entrada = table.Column<TimeOnly>(type: "time(0)", precision: 0, nullable: false),
                    salida = table.Column<TimeOnly>(type: "time(0)", precision: 0, nullable: false),
                    minutos_descanso = table.Column<int>(type: "int", nullable: false),
                    descanso_cuenta = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_horario_dias", x => x.id);
                    table.ForeignKey(
                        name: "FK_horario_dias_horarios_id_horario",
                        column: x => x.id_horario,
                        principalTable: "horarios",
                        principalColumn: "id");
                });

            migrationBuilder.CreateIndex(
                name: "ix_asignaciones_horario_id_empleado",
                table: "asignaciones_horario",
                column: "id_empleado");

            migrationBuilder.CreateIndex(
                name: "ix_asignaciones_horario_id_horario",
                table: "asignaciones_horario",
                column: "id_horario");

            migrationBuilder.CreateIndex(
                name: "uq_asignaciones_horario_fija",
                table: "asignaciones_horario",
                columns: new[] { "id_empleado", "desde" },
                unique: true,
                filter: "[hasta] IS NULL");

            migrationBuilder.CreateIndex(
                name: "uq_cambios_horario_dia",
                table: "cambios_horario",
                columns: new[] { "id_empleado", "fecha" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_horario_dias_dia",
                table: "horario_dias",
                columns: new[] { "id_horario", "desde", "dia_semana" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_horarios_nombre",
                table: "horarios",
                column: "nombre",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "asignaciones_horario");

            migrationBuilder.DropTable(
                name: "cambios_horario");

            migrationBuilder.DropTable(
                name: "horario_dias");

            migrationBuilder.DropTable(
                name: "horarios");
        }
    }
}
