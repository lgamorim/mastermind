using System.Reflection;
using System.Reflection.Emit;
using FluentAssertions;
using Mastermind.WebApp.Services;
using Xunit;

namespace Mastermind.WebApp.UnitTests;

public class AppVersionTests
{
    [Fact]
    public void Should_ReportTheVersionTheBuildWasStampedWith_When_Read()
    {
        // Directory.Build.props stamps every project with the same <Version>, this one included.
        // The SDK stamps every assembly with this attribute, so it is never null here.
        var stamped = typeof(AppVersionTests).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

        AppVersion.Current.Should().Be(stamped);
    }

    // The shape <Version> must keep, so a mistyped bump fails here: major.minor.patch, with
    // -pre between releases, and no +<commit> suffix appended by the build.
    [Fact]
    public void Should_BeAReleaseOrPreReleaseVersion_When_Read()
    {
        AppVersion.Current.Should().MatchRegex(@"^\d+\.\d+\.\d+(-pre)?$");
    }

    [Fact]
    public void Should_SayUnknown_When_TheAssemblyHasNoInformationalVersion()
    {
        // A dynamic assembly carries no attributes the SDK would have stamped.
        var unstamped = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("Unstamped"), AssemblyBuilderAccess.Run);

        var version = AppVersion.Of(unstamped);

        version.Should().Be("unknown");
    }
}
