using Certus.Api.Modules.Organizacion.Application;
using Certus.Api.Modules.Organizacion.Domain;
using Certus.Api.Modules.Organizacion.Infrastructure;
using Certus.Api.Shared;

namespace Certus.Api.Modules.Organizacion.Presentation;

public static class ModuloOrganizacion
{
    public static void AddOrganizacion(this IServiceCollection servicios)
    {
        servicios.AddScoped<IRepositorio<Departamento>, Departamentos>();
        servicios.AddScoped<IRepositorio<Puesto>, Puestos>();
        servicios.AddScoped<IRepositorio<Oficina>, Oficinas>();
        servicios.AddScoped<IJefaturas, Jefaturas>();
        servicios.AddScoped<IDirectorioEmpleados, DirectorioEmpleados>();
        servicios.AddScoped<AdministrarDepartamentos>();
        servicios.AddScoped<AdministrarPuestos>();
        servicios.AddScoped<AdministrarOficinas>();
        servicios.AddScoped<AdministrarJefaturas>();
    }

    public static void MapOrganizacion(this WebApplication app)
    {
        app.MapDepartamentos();
        app.MapPuestos();
        app.MapOficinas();
        app.MapJefaturas();
    }
}
