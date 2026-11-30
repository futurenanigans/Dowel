using Microsoft.Extensions.DependencyInjection;

namespace Dowel.DocsExamples;

internal static class Program
{
    private static void Main()
    {
        ServiceCollection services = new();
        Quickstart.Usage.Register(services);
        CustomQueries.Search.Usage.Register(services);
        Console.WriteLine($"{services.Count} registrations");
    }
}
