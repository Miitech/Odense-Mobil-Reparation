using Microsoft.Extensions.DependencyInjection;

namespace Repair.Abstractions.Startup;

public interface IServiceStartupModule
{
    string Name { get; }
    void ConfigureServices(IServiceCollection services);
}
