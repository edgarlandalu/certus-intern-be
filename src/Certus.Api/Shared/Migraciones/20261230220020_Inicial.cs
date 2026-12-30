using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Certus.Api.Shared.Migraciones
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "auditoria",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    fecha = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    accion = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    id_autor = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    registro = table.Column<string>(type: "varchar(254)", unicode: false, maxLength: 254, nullable: true),
                    campos = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ip = table.Column<string>(type: "varchar(45)", unicode: false, maxLength: 45, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_auditoria", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "departamentos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    nombre = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    descripcion = table.Column<string>(type: "varchar(255)", unicode: false, maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_departamentos", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "fechas_calendario",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    titulo = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    descripcion = table.Column<string>(type: "varchar(max)", unicode: false, nullable: true),
                    tipo = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_fechas_calendario", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "intentos_login",
                columns: table => new
                {
                    email = table.Column<string>(type: "varchar(254)", unicode: false, maxLength: 254, nullable: false),
                    intentos = table.Column<int>(type: "int", nullable: false),
                    vencimiento = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_intentos_login", x => x.email);
                });

            migrationBuilder.CreateTable(
                name: "motivos_permiso",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    nombre = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    con_goce = table.Column<bool>(type: "bit", nullable: false),
                    activo = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_motivos_permiso", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "oficinas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    nombre = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    fecha = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_oficinas", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "puestos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    nombre = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    nivel = table.Column<int>(type: "int", nullable: false),
                    descripcion = table.Column<string>(type: "varchar(255)", unicode: false, maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_puestos", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "roles_catalogo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    nombre = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    rol_base = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    activo = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_roles_catalogo", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "topes_permiso",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    anio = table.Column<int>(type: "int", nullable: false),
                    periodo = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    dias_por_periodo = table.Column<int>(type: "int", nullable: true),
                    dias_por_solicitud = table.Column<int>(type: "int", nullable: true),
                    id_motivo = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_topes_permiso", x => x.id);
                    table.ForeignKey(
                        name: "FK_topes_permiso_motivos_permiso_id_motivo",
                        column: x => x.id_motivo,
                        principalTable: "motivos_permiso",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "perfiles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    nombre = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    id_departamento = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    id_puesto = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    id_oficina = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    estatus = table.Column<string>(type: "varchar(1)", unicode: false, maxLength: 1, nullable: true),
                    fecha = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    actualizacion = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_perfiles", x => x.id);
                    table.ForeignKey(
                        name: "FK_perfiles_departamentos_id_departamento",
                        column: x => x.id_departamento,
                        principalTable: "departamentos",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_perfiles_oficinas_id_oficina",
                        column: x => x.id_oficina,
                        principalTable: "oficinas",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_perfiles_puestos_id_puesto",
                        column: x => x.id_puesto,
                        principalTable: "puestos",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "empleados",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    codigo = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: true),
                    credencial = table.Column<string>(type: "varchar(15)", unicode: false, maxLength: 15, nullable: true),
                    paterno = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: true),
                    materno = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: true),
                    nombre = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: true),
                    estatus = table.Column<string>(type: "varchar(1)", unicode: false, maxLength: 1, nullable: true),
                    genero = table.Column<string>(type: "varchar(1)", unicode: false, maxLength: 1, nullable: true),
                    fecha_nacimiento = table.Column<DateOnly>(type: "date", nullable: true),
                    alta = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    altaIMSS = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    baja = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    bajaIMSS = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    email = table.Column<string>(type: "varchar(150)", unicode: false, maxLength: 150, nullable: true),
                    correoEmpresarial = table.Column<string>(type: "varchar(150)", unicode: false, maxLength: 150, nullable: true),
                    correoPersonal = table.Column<string>(type: "varchar(150)", unicode: false, maxLength: 150, nullable: true),
                    imagen = table.Column<string>(type: "varchar(max)", unicode: false, nullable: true),
                    id_departamento = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    id_puesto = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    id_oficina = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    contrato = table.Column<short>(type: "smallint", nullable: true),
                    id_perfil = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    fecha = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    actualizacion = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    jsonEnvioAltaSap = table.Column<string>(type: "varchar(max)", unicode: false, nullable: true),
                    jsonRespuestaAltaSap = table.Column<string>(type: "varchar(max)", unicode: false, nullable: true),
                    envioBajaSap = table.Column<string>(type: "varchar(1)", unicode: false, maxLength: 1, nullable: true),
                    fechaEnvioBajaSap = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    respuestaBajaSap = table.Column<string>(type: "varchar(max)", unicode: false, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_empleados", x => x.id);
                    table.ForeignKey(
                        name: "FK_empleados_departamentos_id_departamento",
                        column: x => x.id_departamento,
                        principalTable: "departamentos",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_empleados_oficinas_id_oficina",
                        column: x => x.id_oficina,
                        principalTable: "oficinas",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_empleados_perfiles_id_perfil",
                        column: x => x.id_perfil,
                        principalTable: "perfiles",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_empleados_puestos_id_puesto",
                        column: x => x.id_puesto,
                        principalTable: "puestos",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "detalle_departamentos_jefes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    id_departamento = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    id_puesto = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    id_departamento_responde = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    id_empleado = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    fecha_alta = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    estatus = table.Column<string>(type: "varchar(5)", unicode: false, maxLength: 5, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_detalle_departamentos_jefes", x => x.id);
                    table.ForeignKey(
                        name: "FK_detalle_departamentos_jefes_departamentos_id_departamento",
                        column: x => x.id_departamento,
                        principalTable: "departamentos",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_detalle_departamentos_jefes_departamentos_id_departamento_responde",
                        column: x => x.id_departamento_responde,
                        principalTable: "departamentos",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_detalle_departamentos_jefes_empleados_id_empleado",
                        column: x => x.id_empleado,
                        principalTable: "empleados",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_detalle_departamentos_jefes_puestos_id_puesto",
                        column: x => x.id_puesto,
                        principalTable: "puestos",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "permisos_rol",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    id_rol = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    nombre = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    activo = table.Column<bool>(type: "bit", nullable: false),
                    permisos = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    id_autor = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    fecha = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_permisos_rol", x => x.id);
                    table.ForeignKey(
                        name: "FK_permisos_rol_empleados_id_autor",
                        column: x => x.id_autor,
                        principalTable: "empleados",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_permisos_rol_roles_catalogo_id_rol",
                        column: x => x.id_rol,
                        principalTable: "roles_catalogo",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "roles_empleados",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    id_empleado = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    id_rol = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_roles_empleados", x => x.id);
                    table.ForeignKey(
                        name: "FK_roles_empleados_empleados_id_empleado",
                        column: x => x.id_empleado,
                        principalTable: "empleados",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_roles_empleados_roles_catalogo_id_rol",
                        column: x => x.id_rol,
                        principalTable: "roles_catalogo",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "solicitudes_vacaciones",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    id_empleado = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    fecha_inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    fecha_fin = table.Column<DateOnly>(type: "date", nullable: false),
                    dias = table.Column<int>(type: "int", nullable: false),
                    creada_en = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    estatus = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    comentario = table.Column<string>(type: "varchar(255)", unicode: false, maxLength: 255, nullable: true),
                    id_motivo = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_solicitudes_vacaciones", x => x.id);
                    table.ForeignKey(
                        name: "FK_solicitudes_vacaciones_empleados_id_empleado",
                        column: x => x.id_empleado,
                        principalTable: "empleados",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_solicitudes_vacaciones_motivos_permiso_id_motivo",
                        column: x => x.id_motivo,
                        principalTable: "motivos_permiso",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "usuarios",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    email = table.Column<string>(type: "varchar(254)", unicode: false, maxLength: 254, nullable: false),
                    estatus = table.Column<string>(type: "varchar(1)", unicode: false, maxLength: 1, nullable: true),
                    id_empleado = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    password = table.Column<string>(type: "varchar(255)", unicode: false, maxLength: 255, nullable: true),
                    usuarioNuevo = table.Column<bool>(type: "bit", nullable: true),
                    actualizacion = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_usuarios", x => x.id);
                    table.ForeignKey(
                        name: "FK_usuarios_empleados_id_empleado",
                        column: x => x.id_empleado,
                        principalTable: "empleados",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "aprobaciones_vacaciones",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    orden = table.Column<int>(type: "int", nullable: false),
                    nivel = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    estatus = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    id_aprobador = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    motivo = table.Column<string>(type: "varchar(255)", unicode: false, maxLength: 255, nullable: true),
                    resuelta_en = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    id_solicitud = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_aprobaciones_vacaciones", x => x.id);
                    table.ForeignKey(
                        name: "FK_aprobaciones_vacaciones_empleados_id_aprobador",
                        column: x => x.id_aprobador,
                        principalTable: "empleados",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_aprobaciones_vacaciones_solicitudes_vacaciones_id_solicitud",
                        column: x => x.id_solicitud,
                        principalTable: "solicitudes_vacaciones",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "movimientos_vacaciones",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    id_empleado = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    anio_servicio = table.Column<int>(type: "int", nullable: false),
                    dias = table.Column<int>(type: "int", nullable: false),
                    tipo = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    fecha = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    id_solicitud = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    motivo = table.Column<string>(type: "varchar(255)", unicode: false, maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_movimientos_vacaciones", x => x.id);
                    table.ForeignKey(
                        name: "FK_movimientos_vacaciones_empleados_id_empleado",
                        column: x => x.id_empleado,
                        principalTable: "empleados",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_movimientos_vacaciones_solicitudes_vacaciones_id_solicitud",
                        column: x => x.id_solicitud,
                        principalTable: "solicitudes_vacaciones",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "sesiones",
                columns: table => new
                {
                    token_hash = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    id_usuario = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    creacion = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    vencimiento = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sesiones", x => x.token_hash);
                    table.ForeignKey(
                        name: "FK_sesiones_usuarios_id_usuario",
                        column: x => x.id_usuario,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "uq_aprobaciones_vacaciones_orden",
                table: "aprobaciones_vacaciones",
                columns: new[] { "id_solicitud", "orden" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_auditoria_fecha",
                table: "auditoria",
                column: "fecha");

            migrationBuilder.CreateIndex(
                name: "uq_departamentos_nombre",
                table: "departamentos",
                column: "nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_detalle_departamentos_jefes_id_departamento",
                table: "detalle_departamentos_jefes",
                column: "id_departamento");

            migrationBuilder.CreateIndex(
                name: "ix_detalle_departamentos_jefes_id_departamento_responde",
                table: "detalle_departamentos_jefes",
                column: "id_departamento_responde");

            migrationBuilder.CreateIndex(
                name: "ix_detalle_departamentos_jefes_id_empleado",
                table: "detalle_departamentos_jefes",
                column: "id_empleado");

            migrationBuilder.CreateIndex(
                name: "ix_detalle_departamentos_jefes_id_puesto",
                table: "detalle_departamentos_jefes",
                column: "id_puesto");

            migrationBuilder.CreateIndex(
                name: "uq_jefes_vigentes_empleado",
                table: "detalle_departamentos_jefes",
                columns: new[] { "id_departamento", "id_empleado" },
                unique: true,
                filter: "[estatus]='A' AND [id_empleado] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "uq_jefes_vigentes_puesto",
                table: "detalle_departamentos_jefes",
                columns: new[] { "id_departamento", "id_puesto" },
                unique: true,
                filter: "[estatus]='A' AND [id_empleado] IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_empleados_id_departamento",
                table: "empleados",
                column: "id_departamento");

            migrationBuilder.CreateIndex(
                name: "ix_empleados_id_oficina",
                table: "empleados",
                column: "id_oficina");

            migrationBuilder.CreateIndex(
                name: "ix_empleados_id_puesto",
                table: "empleados",
                column: "id_puesto");

            migrationBuilder.CreateIndex(
                name: "uq_empleados_codigo",
                table: "empleados",
                column: "codigo",
                unique: true,
                filter: "[codigo] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_fechas_calendario_fecha",
                table: "fechas_calendario",
                column: "fecha");

            migrationBuilder.CreateIndex(
                name: "ix_intentos_login_vencimiento",
                table: "intentos_login",
                column: "vencimiento");

            migrationBuilder.CreateIndex(
                name: "uq_motivos_permiso_nombre",
                table: "motivos_permiso",
                column: "nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_movimientos_vacaciones_id_empleado",
                table: "movimientos_vacaciones",
                column: "id_empleado");

            migrationBuilder.CreateIndex(
                name: "ix_movimientos_vacaciones_id_solicitud",
                table: "movimientos_vacaciones",
                column: "id_solicitud");

            migrationBuilder.CreateIndex(
                name: "uq_perfiles_nombre",
                table: "perfiles",
                column: "nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_permisos_rol_id_rol",
                table: "permisos_rol",
                column: "id_rol");

            migrationBuilder.CreateIndex(
                name: "uq_puestos_nombre",
                table: "puestos",
                column: "nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_roles_catalogo_nombre",
                table: "roles_catalogo",
                column: "nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_roles_empleados_id_empleado",
                table: "roles_empleados",
                column: "id_empleado",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sesiones_id_usuario",
                table: "sesiones",
                column: "id_usuario");

            migrationBuilder.CreateIndex(
                name: "ix_sesiones_vencimiento",
                table: "sesiones",
                column: "vencimiento");

            migrationBuilder.CreateIndex(
                name: "ix_solicitudes_vacaciones_estatus",
                table: "solicitudes_vacaciones",
                column: "estatus");

            migrationBuilder.CreateIndex(
                name: "ix_solicitudes_vacaciones_id_empleado",
                table: "solicitudes_vacaciones",
                column: "id_empleado");

            migrationBuilder.CreateIndex(
                name: "uq_topes_permiso_anio",
                table: "topes_permiso",
                columns: new[] { "id_motivo", "anio" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_usuarios_email",
                table: "usuarios",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_usuarios_id_empleado",
                table: "usuarios",
                column: "id_empleado",
                unique: true,
                filter: "[id_empleado] IS NOT NULL");

            InsertarDatosIniciales(migrationBuilder);
        }

        // Aquí y no en el modelo: RH puede cambiarlos después y ninguna migración debe devolverlos a su valor original.
        private static void InsertarDatosIniciales(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "roles_catalogo",
                columns: ["id", "nombre", "rol_base", "activo"],
                values: new object[,]
                {
                    { new Guid("0f6a1c52-5b0e-4c43-9a43-0d1f3a7b1e01"), "RH", "RH", true },
                    { new Guid("0f6a1c52-5b0e-4c43-9a43-0d1f3a7b1e02"), "GERENCIA_GENERAL", "GERENCIA_GENERAL", true },
                    { new Guid("0f6a1c52-5b0e-4c43-9a43-0d1f3a7b1e03"), "GERENTE", "GERENTE", true },
                    { new Guid("0f6a1c52-5b0e-4c43-9a43-0d1f3a7b1e04"), "COORDINADOR", "COORDINADOR", true },
                    { new Guid("0f6a1c52-5b0e-4c43-9a43-0d1f3a7b1e05"), "EMPLEADO", "EMPLEADO", true },
                });

            var enfermedad = new Guid("6d2b8e10-3c4f-4a57-8f21-5a9c0e7d2f01");
            var fallecimiento = new Guid("6d2b8e10-3c4f-4a57-8f21-5a9c0e7d2f02");
            var boda = new Guid("6d2b8e10-3c4f-4a57-8f21-5a9c0e7d2f03");
            migrationBuilder.InsertData(
                table: "motivos_permiso",
                columns: ["id", "nombre", "con_goce", "activo"],
                values: new object[,]
                {
                    { enfermedad, "Enfermedad", true, true },
                    { fallecimiento, "Fallecimiento de un familiar", true, true },
                    { boda, "Boda", true, true },
                    { new Guid("6d2b8e10-3c4f-4a57-8f21-5a9c0e7d2f04"), "Personal", false, true },
                });
            migrationBuilder.InsertData(
                table: "topes_permiso",
                columns: ["id", "id_motivo", "anio", "periodo", "dias_por_periodo", "dias_por_solicitud"],
                values: new object[,]
                {
                    { new Guid("b41f7c36-9e02-4d68-a7c5-2e8d1b6f4a01"), enfermedad, 2026, "SEMESTRAL", 1, null },
                    { new Guid("b41f7c36-9e02-4d68-a7c5-2e8d1b6f4a02"), fallecimiento, 2026, "ANUAL", null, 3 },
                    { new Guid("b41f7c36-9e02-4d68-a7c5-2e8d1b6f4a03"), boda, 2026, "ANUAL", null, 3 },
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "aprobaciones_vacaciones");

            migrationBuilder.DropTable(
                name: "auditoria");

            migrationBuilder.DropTable(
                name: "detalle_departamentos_jefes");

            migrationBuilder.DropTable(
                name: "fechas_calendario");

            migrationBuilder.DropTable(
                name: "intentos_login");

            migrationBuilder.DropTable(
                name: "movimientos_vacaciones");

            migrationBuilder.DropTable(
                name: "permisos_rol");

            migrationBuilder.DropTable(
                name: "roles_empleados");

            migrationBuilder.DropTable(
                name: "sesiones");

            migrationBuilder.DropTable(
                name: "topes_permiso");

            migrationBuilder.DropTable(
                name: "solicitudes_vacaciones");

            migrationBuilder.DropTable(
                name: "roles_catalogo");

            migrationBuilder.DropTable(
                name: "usuarios");

            migrationBuilder.DropTable(
                name: "motivos_permiso");

            migrationBuilder.DropTable(
                name: "empleados");

            migrationBuilder.DropTable(
                name: "perfiles");

            migrationBuilder.DropTable(
                name: "departamentos");

            migrationBuilder.DropTable(
                name: "oficinas");

            migrationBuilder.DropTable(
                name: "puestos");
        }
    }
}
