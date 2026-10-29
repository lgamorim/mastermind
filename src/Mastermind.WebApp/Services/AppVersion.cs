using System.Reflection;

namespace Mastermind.WebApp.Services;

// The version the build was stamped with (<Version> in Directory.Build.props), exactly as
// written there, -pre suffix included. A trimmed WebAssembly publish keeps this attribute.
public static class AppVersion
{
    // The SDK stamps every assembly with this attribute, so it is never null here.
    public static string Current { get; } =
        typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
}
