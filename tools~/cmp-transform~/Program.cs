using System;
using System.IO;
using Ezoic.Ads.Editor;

// Applies the "Include Ezoic CMP" and "Include Meta Audience Network" project edits to one
// generated file, in place, the way Editor/EzoicCmpBuildProcessor.cs does during a Unity build.
// For a pbxproj that includes embedding the dist package's dynamic frameworks in the app target.
//   cmp-transform gradle|pbxproj <file> <cmp: include|exclude> [<meta: include|exclude>]
// Meta defaults to include.
//   exit 0: done (the summary line says what changed)
//   exit 1: bad arguments or an unreadable project
//   exit 3: pbxproj with a setting off, but the project links no Ezoic ads product of ezoic-swift-sdk-dist
internal static class Program
{
    private static bool IsChoice(string value)
    {
        return value == "include" || value == "exclude";
    }

    private static int Main(string[] args)
    {
        if ((args.Length != 3 && args.Length != 4) || !IsChoice(args[2]) || (args.Length == 4 && !IsChoice(args[3])))
        {
            Console.Error.WriteLine("usage: cmp-transform gradle|pbxproj <file> include|exclude [include|exclude]");
            return 1;
        }

        string kind = args[0];
        string path = args[1];
        bool includeCmp = args[2] == "include";
        bool includeMeta = args.Length == 3 || args[3] == "include";
        string before = File.ReadAllText(path);

        if (kind == "gradle")
        {
            string after = GradleEzoicExclusions.Apply(before, includeCmp, includeMeta, path.EndsWith(".kts", StringComparison.Ordinal));
            File.WriteAllText(path, after);
            Console.WriteLine("gradle {0}: changed={1} cmpExcluded={2} metaExcluded={3}", path, after != before,
                GradleCmpExclusion.HasExclusion(after), GradleMetaExclusion.HasExclusion(after));
            return 0;
        }

        if (kind == "pbxproj")
        {
            XcodeCmpProduct.Result result = XcodeCmpProduct.Apply(before, includeCmp, includeMeta);
            if (result.Error != null)
            {
                Console.Error.WriteLine(result.Error);
                return 1;
            }

            XcodeEmbedFrameworks.Result embed = XcodeEmbedFrameworks.Apply(result.Text);
            if (embed.Error != null)
            {
                Console.Error.WriteLine(embed.Error);
                return 1;
            }

            File.WriteAllText(path, embed.Text);
            Console.WriteLine("pbxproj {0}: product={1} switched={2} alreadyWanted={3} distPackageFound={4} " +
                              "embedded={5} alreadyEmbedded={6} appTargetFound={7} appLinksAdsProduct={8}",
                path, result.Product, result.Switched, result.AlreadyWanted, result.DistPackageFound,
                embed.Added.Count == 0 ? "none" : string.Join(",", embed.Added), embed.AlreadyEmbedded,
                embed.AppTargetFound, embed.AppLinksAdsProduct);
            return !(includeCmp && includeMeta) && result.Switched == 0 && result.AlreadyWanted == 0 ? 3 : 0;
        }

        Console.Error.WriteLine("unknown kind " + kind);
        return 1;
    }
}
