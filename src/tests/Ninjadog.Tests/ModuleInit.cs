using System.Runtime.CompilerServices;
using Ninjadog.Engine.Core.ValueObjects;

namespace Ninjadog.Tests;

public static class ModuleInit
{
    // The snapshots keep the header they were recorded with, so changing the header does not touch them all.
    private const string RecordedHeader =
        """
        //------------------------------------------------------------------------------
        // This code was powered by the Ninjadog Engine
        //
        // Developed by: Atypical Consulting SRL - Philippe Matray
        // Generated on: [SCRUBBED]
        // Version     : [SCRUBBED]
        //
        // This file is part of a custom software solution crafted to meet your
        // specific needs. For optimal performance and compatibility, modifications
        // should be coordinated with Ninjadog support services.
        //------------------------------------------------------------------------------
        """;

    [ModuleInitializer]
    public static void Init()
    {
        VerifierSettings.AddScrubber(content => content.Replace(
            NinjadogContentFile.Header,
            RecordedHeader));
    }
}
