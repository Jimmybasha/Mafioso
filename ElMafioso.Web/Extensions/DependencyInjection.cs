
using Undercover.Web.Services;

namespace Undercover.Web.Extensions;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(
        this IServiceCollection services)
    {
        services.AddSingleton<RoomService>();

        return services;
    }
}
