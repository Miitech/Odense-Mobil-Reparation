namespace Repair.Abstractions.Startup;

public interface IApplicationStartupModule<TApplicationBuilder>
{
    string Name { get; }
    void ConfigureApplication(TApplicationBuilder app);
}
