using System.Reflection;

namespace Mastermind.WebApp.Services;

// The version the build was stamped with (<Version> in Directory.Build.props), exactly as
// written there, -pre suffix included. A trimmed WebAssembly publish keeps this attribute.
public static class AppVersion
{
    public static string Current { get; } = Of(typeof(AppVersion).Assembly);

    // The SDK stamps every assembly it builds, but Current is read while the layout renders,
    // so an assembly without the stamp says so in the footer instead of breaking every page.
    public static string Of(Assembly assembly) =>
        assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
}
