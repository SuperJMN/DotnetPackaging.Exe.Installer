using FluentAssertions;

namespace DotnetPackaging.Exe.Installer.Tests;

public class StartupTests
{
    // Avalonia refuses to start without one, and nothing else in the build notices that it is missing
    [Fact]
    public void Avalonia_has_a_text_shaping_system()
    {
        Program.BuildAvaloniaApp().TextShapingSubsystemInitializer.Should().NotBeNull();
    }
}
