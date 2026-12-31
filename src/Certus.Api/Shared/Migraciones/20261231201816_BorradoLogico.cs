using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Certus.Api.Shared.Migraciones
{
    /// <inheritdoc />
    public partial class BorradoLogico : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "uq_roles_empleados_id_empleado",
                table: "roles_empleados");

            migrationBuilder.DropIndex(
                name: "uq_horario_dias_dia",
                table: "horario_dias");

            migrationBuilder.DropIndex(
                name: "uq_cambios_horario_dia",
                table: "cambios_horario");

            migrationBuilder.DropIndex(
                name: "uq_asignaciones_horario_fija",
                table: "asignaciones_horario");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "borrado_en",
                table: "roles_empleados",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "estatus",
                table: "roles_empleados",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<Guid>(
                name: "id_borrado_por",
                table: "roles_empleados",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "borrado_en",
                table: "horario_dias",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "estatus",
                table: "horario_dias",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<Guid>(
                name: "id_borrado_por",
                table: "horario_dias",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "borrado_en",
                table: "fechas_calendario",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "estatus",
                table: "fechas_calendario",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<Guid>(
                name: "id_borrado_por",
                table: "fechas_calendario",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "borrado_en",
                table: "cambios_horario",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "estatus",
                table: "cambios_horario",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<Guid>(
                name: "id_borrado_por",
                table: "cambios_horario",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "motivo_borrado",
                table: "cambios_horario",
                type: "varchar(255)",
                unicode: false,
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "borrado_en",
                table: "asignaciones_horario",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "estatus",
                table: "asignaciones_horario",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<Guid>(
                name: "id_borrado_por",
                table: "asignaciones_horario",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "motivo_borrado",
                table: "asignaciones_horario",
                type: "varchar(255)",
                unicode: false,
                maxLength: 255,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "uq_roles_empleados_id_empleado",
                table: "roles_empleados",
                column: "id_empleado",
                unique: true,
                filter: "[estatus] = 1");

            migrationBuilder.CreateIndex(
                name: "uq_horario_dias_dia",
                table: "horario_dias",
                columns: new[] { "id_horario", "desde", "dia_semana" },
                unique: true,
                filter: "[estatus] = 1");

            migrationBuilder.CreateIndex(
                name: "uq_cambios_horario_dia",
                table: "cambios_horario",
                columns: new[] { "id_empleado", "fecha" },
                unique: true,
                filter: "[estatus] = 1");

            migrationBuilder.CreateIndex(
                name: "uq_asignaciones_horario_fija",
                table: "asignaciones_horario",
                columns: new[] { "id_empleado", "desde" },
                unique: true,
                filter: "[hasta] IS NULL AND [estatus] = 1");

            migrationBuilder.AddForeignKey(
                name: "FK_asignaciones_horario_empleados_id_borrado_por",
                table: "asignaciones_horario",
                column: "id_borrado_por",
                principalTable: "empleados",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_cambios_horario_empleados_id_borrado_por",
                table: "cambios_horario",
                column: "id_borrado_por",
                principalTable: "empleados",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_fechas_calendario_empleados_id_borrado_por",
                table: "fechas_calendario",
                column: "id_borrado_por",
                principalTable: "empleados",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_horario_dias_empleados_id_borrado_por",
                table: "horario_dias",
                column: "id_borrado_por",
                principalTable: "empleados",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_roles_empleados_empleados_id_borrado_por",
                table: "roles_empleados",
                column: "id_borrado_por",
                principalTable: "empleados",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Sin esto, lo borrado volvería a estar activo: por ejemplo, un rol que se le quitó a alguien.
            foreach (var tabla in new[]
            {
                "asignaciones_horario", "cambios_horario", "horario_dias", "fechas_calendario", "roles_empleados",
            })
            {
                migrationBuilder.Sql($"DELETE FROM {tabla} WHERE estatus = 0;");
            }

            migrationBuilder.DropForeignKey(
                name: "FK_asignaciones_horario_empleados_id_borrado_por",
                table: "asignaciones_horario");

            migrationBuilder.DropForeignKey(
                name: "FK_cambios_horario_empleados_id_borrado_por",
                table: "cambios_horario");

            migrationBuilder.DropForeignKey(
                name: "FK_fechas_calendario_empleados_id_borrado_por",
                table: "fechas_calendario");

            migrationBuilder.DropForeignKey(
                name: "FK_horario_dias_empleados_id_borrado_por",
                table: "horario_dias");

            migrationBuilder.DropForeignKey(
                name: "FK_roles_empleados_empleados_id_borrado_por",
                table: "roles_empleados");

            migrationBuilder.DropIndex(
                name: "uq_roles_empleados_id_empleado",
                table: "roles_empleados");

            migrationBuilder.DropIndex(
                name: "uq_horario_dias_dia",
                table: "horario_dias");

            migrationBuilder.DropIndex(
                name: "uq_cambios_horario_dia",
                table: "cambios_horario");

            migrationBuilder.DropIndex(
                name: "uq_asignaciones_horario_fija",
                table: "asignaciones_horario");

            migrationBuilder.DropColumn(
                name: "borrado_en",
                table: "roles_empleados");

            migrationBuilder.DropColumn(
                name: "estatus",
                table: "roles_empleados");

            migrationBuilder.DropColumn(
                name: "id_borrado_por",
                table: "roles_empleados");

            migrationBuilder.DropColumn(
                name: "borrado_en",
                table: "horario_dias");

            migrationBuilder.DropColumn(
                name: "estatus",
                table: "horario_dias");

            migrationBuilder.DropColumn(
                name: "id_borrado_por",
                table: "horario_dias");

            migrationBuilder.DropColumn(
                name: "borrado_en",
                table: "fechas_calendario");

            migrationBuilder.DropColumn(
                name: "estatus",
                table: "fechas_calendario");

            migrationBuilder.DropColumn(
                name: "id_borrado_por",
                table: "fechas_calendario");

            migrationBuilder.DropColumn(
                name: "borrado_en",
                table: "cambios_horario");

            migrationBuilder.DropColumn(
                name: "estatus",
                table: "cambios_horario");

            migrationBuilder.DropColumn(
                name: "id_borrado_por",
                table: "cambios_horario");

            migrationBuilder.DropColumn(
                name: "motivo_borrado",
                table: "cambios_horario");

            migrationBuilder.DropColumn(
                name: "borrado_en",
                table: "asignaciones_horario");

            migrationBuilder.DropColumn(
                name: "estatus",
                table: "asignaciones_horario");

            migrationBuilder.DropColumn(
                name: "id_borrado_por",
                table: "asignaciones_horario");

            migrationBuilder.DropColumn(
                name: "motivo_borrado",
                table: "asignaciones_horario");

            migrationBuilder.CreateIndex(
                name: "uq_roles_empleados_id_empleado",
                table: "roles_empleados",
                column: "id_empleado",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_horario_dias_dia",
                table: "horario_dias",
                columns: new[] { "id_horario", "desde", "dia_semana" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_cambios_horario_dia",
                table: "cambios_horario",
                columns: new[] { "id_empleado", "fecha" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_asignaciones_horario_fija",
                table: "asignaciones_horario",
                columns: new[] { "id_empleado", "desde" },
                unique: true,
                filter: "[hasta] IS NULL");
        }
    }
}
