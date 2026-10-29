using System.Reflection;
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

    [Fact]
    public void Should_LeaveOutTheSourceRevision_When_Read()
    {
        AppVersion.Current.Should().NotContain("+");
    }
}
