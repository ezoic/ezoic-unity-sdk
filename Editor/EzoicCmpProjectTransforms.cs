using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

// The build-time edits behind the "Include Ezoic CMP" and "Include Meta Audience Network"
// settings, as plain text transforms on the generated Gradle and Xcode project files. Nothing here
// references UnityEngine or UnityEditor, so the unit tests (tools~/tests~) and the CI project
// checks (tools~/cmp-transform~) run this file under plain .NET. EzoicCmpBuildProcessor.cs calls
// it from the Unity build callbacks.
namespace Ezoic.Ads.Editor
{
    /// <summary>
    /// A <c>configurations.all { exclude ... }</c> block in a Gradle build script, between marker
    /// comments, so applying it again changes nothing and applying it with <c>exclude</c> false
    /// takes it out again.
    /// </summary>
    internal sealed class GradleExclusionBlock
    {
        private readonly string _beginMarker;
        private readonly string _endMarker;
        private readonly string _reason;
        private readonly string[,] _modules;
        private readonly Regex _pattern;

        /// <param name="modules">Rows of { group, module } to exclude.</param>
        internal GradleExclusionBlock(string beginMarker, string endMarker, string reason, string[,] modules)
        {
            _beginMarker = beginMarker;
            _endMarker = endMarker;
            _reason = reason;
            _modules = modules;
            _pattern = new Regex(
                @"(?:\r?\n)?[ \t]*" + Regex.Escape(beginMarker) + @"[^\n]*\n.*?" + Regex.Escape(endMarker) + @"[^\n]*(?:\n|$)",
                RegexOptions.Singleline);
        }

        /// <summary>
        /// Returns <paramref name="script"/> (a module's build.gradle, or build.gradle.kts when
        /// <paramref name="kotlinDsl"/> is true) with the block at the end when
        /// <paramref name="exclude"/> is true, and without it when false.
        /// </summary>
        internal string Apply(string script, bool exclude, bool kotlinDsl)
        {
            if (script == null)
            {
                throw new ArgumentNullException(nameof(script));
            }

            string text = _pattern.Replace(script, string.Empty);
            if (!exclude)
            {
                return text;
            }

            string newline = script.Contains("\r\n") ? "\r\n" : "\n";
            var block = new StringBuilder(text);
            if (text.Length > 0 && !text.EndsWith("\n", StringComparison.Ordinal))
            {
                block.Append(newline);
            }

            block.Append(newline)
                .Append(_beginMarker).Append(' ').Append(_reason).Append(newline)
                .Append("configurations.all {").Append(newline);
            for (int i = 0; i < _modules.GetLength(0); i++)
            {
                string group = _modules[i, 0];
                string module = _modules[i, 1];
                block.Append(kotlinDsl
                        ? "    exclude(group = \"" + group + "\", module = \"" + module + "\")"
                        : "    exclude group: '" + group + "', module: '" + module + "'")
                    .Append(newline);
            }

            block.Append('}').Append(newline)
                .Append(_endMarker).Append(newline);
            return block.ToString();
        }

        /// <summary>Whether <paramref name="script"/> carries the block.</summary>
        internal bool IsIn(string script)
        {
            return script != null && _pattern.IsMatch(script);
        }
    }

    /// <summary>
    /// Adds (or removes) the Gradle exclude that leaves <c>com.ezoic.sdk:ezoic-cmp-sdk</c> out of
    /// an Android build: <c>configurations.all { exclude group: 'com.ezoic.sdk', module: 'ezoic-cmp-sdk' }</c>.
    /// </summary>
    internal static class GradleCmpExclusion
    {
        internal const string Group = "com.ezoic.sdk";
        internal const string Module = "ezoic-cmp-sdk";
        internal const string BeginMarker = "// BEGIN Ezoic CMP exclusion";
        internal const string EndMarker = "// END Ezoic CMP exclusion";

        private static readonly GradleExclusionBlock Block = new GradleExclusionBlock(
            BeginMarker, EndMarker,
            "(Include Ezoic CMP is off in Project Settings > Ezoic; added by com.ezoic.ads at build time)",
            new[,] { { Group, Module } });

        /// <summary>
        /// Returns <paramref name="script"/> with the exclusion block present when
        /// <paramref name="includeCmp"/> is false and absent when it is true.
        /// </summary>
        internal static string Apply(string script, bool includeCmp, bool kotlinDsl = false)
        {
            return Block.Apply(script, !includeCmp, kotlinDsl);
        }

        /// <summary>Whether <paramref name="script"/> carries the exclusion block.</summary>
        internal static bool HasExclusion(string script)
        {
            return Block.IsIn(script);
        }
    }

    /// <summary>
    /// Adds (or removes) the Gradle exclude that leaves Meta Audience Network out of an Android
    /// build: Google's Meta mediation adapter <c>com.google.ads.mediation:facebook</c>, which
    /// <c>com.ezoic.sdk:ezoic-ads-sdk</c> depends on from 1.29.0, and the Meta Audience Network
    /// SDK <c>com.facebook.android:audience-network-sdk</c> it brings.
    /// </summary>
    internal static class GradleMetaExclusion
    {
        internal const string AdapterGroup = "com.google.ads.mediation";
        internal const string AdapterModule = "facebook";
        internal const string SdkGroup = "com.facebook.android";
        internal const string SdkModule = "audience-network-sdk";
        internal const string BeginMarker = "// BEGIN Ezoic Meta Audience Network exclusion";
        internal const string EndMarker = "// END Ezoic Meta Audience Network exclusion";

        private static readonly GradleExclusionBlock Block = new GradleExclusionBlock(
            BeginMarker, EndMarker,
            "(Include Meta Audience Network is off in Project Settings > Ezoic; added by com.ezoic.ads at build time)",
            new[,] { { AdapterGroup, AdapterModule }, { SdkGroup, SdkModule } });

        /// <summary>
        /// Returns <paramref name="script"/> with the exclusion block present when
        /// <paramref name="includeMeta"/> is false and absent when it is true.
        /// </summary>
        internal static string Apply(string script, bool includeMeta, bool kotlinDsl = false)
        {
            return Block.Apply(script, !includeMeta, kotlinDsl);
        }

        /// <summary>Whether <paramref name="script"/> carries the exclusion block.</summary>
        internal static bool HasExclusion(string script)
        {
            return Block.IsIn(script);
        }
    }

    /// <summary>Both Gradle exclusions, as the build applies them to each module.</summary>
    internal static class GradleEzoicExclusions
    {
        /// <summary>
        /// Returns <paramref name="script"/> with the CMP block when <paramref name="includeCmp"/>
        /// is false and the Meta block when <paramref name="includeMeta"/> is false, in that order,
        /// after the rest of the script. The same settings always give the same text.
        /// </summary>
        internal static string Apply(string script, bool includeCmp, bool includeMeta, bool kotlinDsl = false)
        {
            return GradleMetaExclusion.Apply(GradleCmpExclusion.Apply(script, includeCmp, kotlinDsl), includeMeta, kotlinDsl);
        }
    }

    /// <summary>
    /// Switches the ads product of <c>ezoic-swift-sdk-dist</c> that the generated Xcode project
    /// links to the one the settings ask for:
    /// <list type="bullet">
    /// <item>CMP on, Meta on: <c>EzoicAdsSDK</c> (what EDM's iOS Resolver adds)</item>
    /// <item>CMP off, Meta on: <c>EzoicAdsSDKWithoutCMP</c></item>
    /// <item>CMP on, Meta off: <c>EzoicAdsSDKNoMeta</c></item>
    /// <item>CMP off, Meta off: <c>EzoicAdsSDKWithoutCMPNoMeta</c></item>
    /// </list>
    /// Only <c>XCSwiftPackageProductDependency</c> objects of the dist package whose product name
    /// is exactly one of these four change (their <c>productName</c>, plus the matching comments);
    /// every target that links the product follows. Other products of the package
    /// (<c>EzoicCmpSDK</c>) and other packages stay as they are, so applying it twice changes nothing.
    /// </summary>
    internal static class XcodeCmpProduct
    {
        internal const string WithCmp = "EzoicAdsSDK";
        internal const string WithoutCmp = "EzoicAdsSDKWithoutCMP";
        internal const string WithCmpNoMeta = "EzoicAdsSDKNoMeta";
        internal const string WithoutCmpNoMeta = "EzoicAdsSDKWithoutCMPNoMeta";
        internal const string DistRepository = "ezoic-swift-sdk-dist";

        private static readonly HashSet<string> AdsProducts = new HashSet<string>(StringComparer.Ordinal)
        {
            WithCmp, WithoutCmp, WithCmpNoMeta, WithoutCmpNoMeta,
        };

        internal struct Result
        {
            /// <summary>The project text after the switch (the input when nothing changed or on error).</summary>
            public string Text;

            /// <summary>The product the settings ask for.</summary>
            public string Product;

            /// <summary>Product dependencies switched by this call.</summary>
            public int Switched;

            /// <summary>Product dependencies that already named the wanted product.</summary>
            public int AlreadyWanted;

            /// <summary>Whether the project references the ezoic-swift-sdk-dist package at all.</summary>
            public bool DistPackageFound;

            /// <summary>Set when the project could not be parsed; Text is then the input.</summary>
            public string Error;
        }

        /// <summary>The ads product for the two settings.</summary>
        internal static string ProductFor(bool includeCmp, bool includeMeta)
        {
            if (includeMeta)
            {
                return includeCmp ? WithCmp : WithoutCmp;
            }

            return includeCmp ? WithCmpNoMeta : WithoutCmpNoMeta;
        }

        /// <summary>
        /// Links <see cref="ProductFor"/>(<paramref name="includeCmp"/>, <paramref name="includeMeta"/>)
        /// in place of whichever of the four ads products the project links.
        /// </summary>
        internal static Result Apply(string pbxproj, bool includeCmp, bool includeMeta = true)
        {
            if (pbxproj == null)
            {
                throw new ArgumentNullException(nameof(pbxproj));
            }

            string to = ProductFor(includeCmp, includeMeta);
            var result = new Result { Text = pbxproj, Product = to };

            Dictionary<string, PbxValue> objects;
            try
            {
                objects = PbxParser.ParseObjects(pbxproj);
            }
            catch (FormatException e)
            {
                result.Error = e.Message;
                return result;
            }

            var distPackages = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in objects)
            {
                if (entry.Value.Isa == "XCRemoteSwiftPackageReference")
                {
                    string url = entry.Value.Scalar("repositoryURL");
                    if (url != null && url.IndexOf(DistRepository, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        distPackages.Add(entry.Key);
                    }
                }
            }

            result.DistPackageFound = distPackages.Count > 0;
            var edits = new List<PbxValue>();
            var switched = new List<KeyValuePair<string, string>>(); // dependency id, previous product
            foreach (var entry in objects)
            {
                PbxValue dependency = entry.Value;
                if (dependency.Isa != "XCSwiftPackageProductDependency")
                {
                    continue;
                }

                string package = dependency.Scalar("package");
                if (package == null || !distPackages.Contains(package))
                {
                    continue;
                }

                PbxValue productName;
                if (!dependency.Entries.TryGetValue("productName", out productName) || productName.Text == null)
                {
                    continue;
                }

                // Whole names only: EzoicAdsSDK is a prefix of the other three.
                if (productName.Text == to)
                {
                    result.AlreadyWanted++;
                }
                else if (AdsProducts.Contains(productName.Text))
                {
                    edits.Add(productName);
                    switched.Add(new KeyValuePair<string, string>(entry.Key, productName.Text));
                }
            }

            if (edits.Count == 0)
            {
                return result;
            }

            edits.Sort((a, b) => b.Start.CompareTo(a.Start));
            var text = new StringBuilder(pbxproj);
            foreach (PbxValue value in edits)
            {
                text.Remove(value.Start, value.End - value.Start).Insert(value.Start, to);
            }

            string updated = text.ToString();
            foreach (var pair in switched)
            {
                string id = pair.Key;
                string from = pair.Value;

                // "<id> /* EzoicAdsSDK */" wherever the dependency is referenced.
                updated = Regex.Replace(updated,
                    @"(?<![0-9A-Za-z_])" + Regex.Escape(id) + @"(\s*)/\*\s*" + Regex.Escape(from) + @"\s*\*/",
                    m => id + m.Groups[1].Value + "/* " + to + " */");

                // "<build file id> /* EzoicAdsSDK in Frameworks */" for the build files that link it.
                foreach (var entry in objects)
                {
                    if (entry.Value.Isa == "PBXBuildFile" && entry.Value.Scalar("productRef") == id)
                    {
                        string buildFile = entry.Key;
                        updated = Regex.Replace(updated,
                            @"(?<![0-9A-Za-z_])" + Regex.Escape(buildFile) + @"(\s*)/\*\s*" + Regex.Escape(from) + @"( in [^*]*?)\s*\*/",
                            m => buildFile + m.Groups[1].Value + "/* " + to + m.Groups[2].Value + " */");
                    }
                }
            }

            result.Text = updated;
            result.Switched = edits.Count;
            return result;
        }
    }

    /// <summary>
    /// Embeds the dynamic frameworks that the <c>ezoic-swift-sdk-dist</c> ads products bring into
    /// Unity's app target (<c>Unity-iPhone</c>).
    /// <para>
    /// EDM's iOS Resolver links the ads product to <c>UnityFramework</c>. Xcode embeds a Swift
    /// package's dynamic frameworks only into an app target that links the package itself, so
    /// <c>UnityFramework</c> would load <c>@rpath/InMobiSDK.framework</c> (and Amazon's and Prebid's
    /// Open Measurement frameworks) from an app that doesn't contain them, and the app would stop at
    /// launch on a device. Debug simulator builds hide this: Xcode adds an absolute rpath to the
    /// build folder. This adds the frameworks, from the build products folder, to the app target's
    /// "Embed Frameworks" phase (creating the phase if needed), signed on copy.
    /// </para>
    /// Nothing changes when no target links an ads product of the dist package, when the app target
    /// links one itself (Xcode then embeds them), or when a framework is already embedded, so applying
    /// it twice changes nothing. tools~/ios-cmp-link~/check.sh archives an app and fails if
    /// <c>UnityFramework</c> loads any <c>@rpath</c> framework the app doesn't embed, which keeps
    /// <see cref="Frameworks"/> in step with the dist package.
    /// </summary>
    internal static class XcodeEmbedFrameworks
    {
        internal const string AppTargetName = "Unity-iPhone";

        /// <summary>The dynamic frameworks every ads product of the dist package links.</summary>
        internal static readonly string[] Frameworks =
        {
            "InMobiSDK.framework",        // InMobi SDK, through Google's InMobi adapter
            "DTBiOSSDK.framework",        // Amazon Publisher Services
            "OMSDK_Prebidorg.framework",  // Prebid Mobile's Open Measurement SDK
        };

        private static readonly HashSet<string> AdsProducts = new HashSet<string>(StringComparer.Ordinal)
        {
            XcodeCmpProduct.WithCmp, XcodeCmpProduct.WithoutCmp, XcodeCmpProduct.WithCmpNoMeta, XcodeCmpProduct.WithoutCmpNoMeta,
        };

        internal struct Result
        {
            /// <summary>The project text after the edit (the input when nothing changed or on error).</summary>
            public string Text;

            /// <summary>Whether a target links an ads product of ezoic-swift-sdk-dist.</summary>
            public bool AdsProductLinked;

            /// <summary>Whether the project has the Unity-iPhone application target.</summary>
            public bool AppTargetFound;

            /// <summary>Whether the app target links an ads product itself (Xcode embeds then; nothing is added).</summary>
            public bool AppLinksAdsProduct;

            /// <summary>Frameworks added to the app target's Embed Frameworks phase by this call.</summary>
            public List<string> Added;

            /// <summary>Frameworks the app target already embedded.</summary>
            public int AlreadyEmbedded;

            /// <summary>Set when the project could not be parsed; Text is then the input.</summary>
            public string Error;
        }

        internal static Result Apply(string pbxproj)
        {
            if (pbxproj == null)
            {
                throw new ArgumentNullException(nameof(pbxproj));
            }

            var result = new Result { Text = pbxproj, Added = new List<string>() };
            PbxValue root;
            try
            {
                root = PbxParser.ParseRoot(pbxproj);
            }
            catch (FormatException e)
            {
                result.Error = e.Message;
                return result;
            }

            PbxValue objectsValue = root.Entries["objects"];
            Dictionary<string, PbxValue> objects = objectsValue.Entries;

            var adsDependencies = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in objects)
            {
                if (entry.Value.Isa != "XCSwiftPackageProductDependency" || !AdsProducts.Contains(entry.Value.Scalar("productName") ?? ""))
                {
                    continue;
                }

                PbxValue package;
                string url = objects.TryGetValue(entry.Value.Scalar("package") ?? "", out package) ? package.Scalar("repositoryURL") : null;
                if (url != null && url.IndexOf(XcodeCmpProduct.DistRepository, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    adsDependencies.Add(entry.Key);
                }
            }

            var adsBuildFiles = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in objects)
            {
                if (entry.Value.Isa == "PBXBuildFile" && adsDependencies.Contains(entry.Value.Scalar("productRef") ?? ""))
                {
                    adsBuildFiles.Add(entry.Key);
                }
            }

            result.AdsProductLinked = adsBuildFiles.Count > 0;
            PbxValue app = null;
            foreach (var entry in objects)
            {
                if (entry.Value.Isa == "PBXNativeTarget" && entry.Value.Scalar("name") == AppTargetName &&
                    entry.Value.Scalar("productType") == "com.apple.product-type.application")
                {
                    app = entry.Value;
                    break;
                }
            }

            result.AppTargetFound = app != null;
            if (!result.AdsProductLinked || app == null)
            {
                return result;
            }

            PbxValue phases;
            if (!app.Entries.TryGetValue("buildPhases", out phases) || phases.Items == null)
            {
                result.Error = "project.pbxproj: the " + AppTargetName + " target has no buildPhases";
                return result;
            }

            PbxValue embedPhase = null;
            foreach (PbxValue phaseId in phases.Items)
            {
                PbxValue phase;
                if (phaseId.Text == null || !objects.TryGetValue(phaseId.Text, out phase) || phase.Entries == null)
                {
                    continue;
                }

                PbxValue files;
                if (phase.Entries.TryGetValue("files", out files) && files.Items != null)
                {
                    foreach (PbxValue file in files.Items)
                    {
                        if (file.Text != null && adsBuildFiles.Contains(file.Text))
                        {
                            result.AppLinksAdsProduct = true;
                        }
                    }
                }

                if (embedPhase == null && phase.Isa == "PBXCopyFilesBuildPhase" && phase.Scalar("dstSubfolderSpec") == "10" &&
                    string.IsNullOrEmpty(phase.Scalar("dstPath")) && files != null && files.Items != null)
                {
                    embedPhase = phase;
                }
            }

            if (result.AppLinksAdsProduct)
            {
                return result;
            }

            var embedded = new HashSet<string>(StringComparer.Ordinal);
            if (embedPhase != null)
            {
                foreach (PbxValue file in embedPhase.Entries["files"].Items)
                {
                    PbxValue buildFile, fileRef;
                    if (file.Text != null && objects.TryGetValue(file.Text, out buildFile) &&
                        objects.TryGetValue(buildFile.Scalar("fileRef") ?? "", out fileRef))
                    {
                        string path = fileRef.Scalar("path") ?? fileRef.Scalar("name") ?? "";
                        embedded.Add(path.Substring(path.LastIndexOf('/') + 1));
                    }
                }
            }

            PbxValue mainGroupValue = null;
            foreach (var entry in objects)
            {
                PbxValue group;
                if (entry.Value.Isa == "PBXProject" && objects.TryGetValue(entry.Value.Scalar("mainGroup") ?? "", out group))
                {
                    group.Entries.TryGetValue("children", out mainGroupValue);
                    break;
                }
            }

            if (mainGroupValue == null || mainGroupValue.Items == null)
            {
                result.Error = "project.pbxproj: no main group";
                return result;
            }

            var ids = new HashSet<string>(objects.Keys, StringComparer.Ordinal);
            var newObjects = new StringBuilder();
            var embedItems = new StringBuilder();
            var groupItems = new StringBuilder();
            foreach (string framework in Frameworks)
            {
                if (embedded.Contains(framework))
                {
                    result.AlreadyEmbedded++;
                    continue;
                }

                string fileRefId = NewId(ids, framework + "/fileRef");
                string buildFileId = NewId(ids, framework + "/embed");
                newObjects.Append("\n\t\t").Append(fileRefId).Append(" /* ").Append(framework)
                    .Append(" */ = {isa = PBXFileReference; lastKnownFileType = wrapper.framework; path = ").Append(framework)
                    .Append("; sourceTree = BUILT_PRODUCTS_DIR; };");
                newObjects.Append("\n\t\t").Append(buildFileId).Append(" /* ").Append(framework)
                    .Append(" in Embed Frameworks */ = {isa = PBXBuildFile; fileRef = ").Append(fileRefId).Append(" /* ").Append(framework)
                    .Append(" */; settings = {ATTRIBUTES = (CodeSignOnCopy, RemoveHeadersOnCopy, ); }; };");
                embedItems.Append(buildFileId).Append(" /* ").Append(framework).Append(" in Embed Frameworks */,\n");
                groupItems.Append(fileRefId).Append(" /* ").Append(framework).Append(" */,\n");
                result.Added.Add(framework);
            }

            if (result.Added.Count == 0)
            {
                return result;
            }

            // Insertions as (offset, text), applied from the end so earlier offsets stay valid.
            var insertions = new List<KeyValuePair<int, string>>();
            if (embedPhase != null)
            {
                insertions.Add(AppendToArray(pbxproj, embedPhase.Entries["files"], embedItems.ToString()));
            }
            else
            {
                string phaseId = NewId(ids, "Embed Frameworks/phase");
                newObjects.Append("\n\t\t").Append(phaseId).Append(" /* Embed Frameworks */ = {\n")
                    .Append("\t\t\tisa = PBXCopyFilesBuildPhase;\n")
                    .Append("\t\t\tbuildActionMask = 2147483647;\n")
                    .Append("\t\t\tdstPath = \"\";\n")
                    .Append("\t\t\tdstSubfolderSpec = 10;\n")
                    .Append("\t\t\tfiles = (\n");
                foreach (string line in embedItems.ToString().Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    newObjects.Append("\t\t\t\t").Append(line).Append('\n');
                }

                newObjects.Append("\t\t\t);\n")
                    .Append("\t\t\tname = \"Embed Frameworks\";\n")
                    .Append("\t\t\trunOnlyForDeploymentPostprocessing = 0;\n")
                    .Append("\t\t};");
                insertions.Add(AppendToArray(pbxproj, phases, phaseId + " /* Embed Frameworks */,\n"));
            }

            insertions.Add(AppendToArray(pbxproj, mainGroupValue, groupItems.ToString()));
            insertions.Add(new KeyValuePair<int, string>(objectsValue.Start + 1, newObjects.ToString()));
            insertions.Sort((a, b) => b.Key.CompareTo(a.Key));
            var text = new StringBuilder(pbxproj);
            foreach (var insertion in insertions)
            {
                text.Insert(insertion.Key, insertion.Value);
            }

            result.Text = text.ToString();
            return result;
        }

        /// <summary>
        /// The insertion that appends <paramref name="lines"/> ("item,\n" each) as the last items of
        /// <paramref name="array"/>, adding the comma a last item without one needs.
        /// </summary>
        private static KeyValuePair<int, string> AppendToArray(string pbxproj, PbxValue array, string lines)
        {
            int close = array.End - 1;
            int lineStart = pbxproj.LastIndexOf('\n', close) + 1;
            string closeIndent = pbxproj.Substring(lineStart, close - lineStart);
            bool closeOnOwnLine = closeIndent.Trim().Length == 0;
            var text = new StringBuilder();
            if (array.Items.Count > 0 && !array.TrailingComma)
            {
                text.Append(',');
            }

            string itemIndent = closeOnOwnLine ? closeIndent + "\t" : " ";
            if (!closeOnOwnLine)
            {
                text.Append('\n');
            }

            bool first = closeOnOwnLine;
            foreach (string line in lines.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                // The closing parenthesis already sits after closeIndent: the first item reuses it.
                text.Append(first ? "\t" : itemIndent).Append(line).Append('\n');
                first = false;
            }

            text.Append(closeOnOwnLine ? closeIndent : string.Empty);
            return new KeyValuePair<int, string>(close, text.ToString());
        }

        /// <summary>A 24-hex-digit object id derived from <paramref name="seed"/>, unused in <paramref name="ids"/>.</summary>
        private static string NewId(HashSet<string> ids, string seed)
        {
            using (MD5 md5 = MD5.Create())
            {
                for (int attempt = 0; ; attempt++)
                {
                    byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes("com.ezoic.ads/" + seed + "/" + attempt));
                    var id = new StringBuilder(24);
                    for (int i = 0; i < 12; i++)
                    {
                        id.Append(hash[i].ToString("X2", CultureInfo.InvariantCulture));
                    }

                    if (ids.Add(id.ToString()))
                    {
                        return id.ToString();
                    }
                }
            }
        }
    }

    /// <summary>A parsed value of an old-style (OpenStep) property list, with its source span.</summary>
    internal sealed class PbxValue
    {
        /// <summary>The unquoted string for a scalar; null for a dictionary or an array.</summary>
        public string Text;

        /// <summary>Dictionary entries; null for a scalar or an array.</summary>
        public Dictionary<string, PbxValue> Entries;

        /// <summary>Array items; null for a scalar or a dictionary.</summary>
        public List<PbxValue> Items;

        /// <summary>For an array: whether its last item is followed by a comma.</summary>
        public bool TrailingComma;

        /// <summary>Source span of the value (for a quoted scalar, including the quotes).</summary>
        public int Start;
        public int End;

        public string Isa => Scalar("isa");

        public string Scalar(string key)
        {
            PbxValue value;
            return Entries != null && Entries.TryGetValue(key, out value) ? value.Text : null;
        }
    }

    /// <summary>
    /// A small reader for project.pbxproj (an old-style property list): dictionaries, arrays,
    /// quoted and bare strings, <c>/* */</c> and <c>//</c> comments. Enough to find objects by
    /// <c>isa</c> and edit a value in place without rewriting the rest of the file.
    /// </summary>
    internal sealed class PbxParser
    {
        private readonly string _s;
        private int _i;

        private PbxParser(string s)
        {
            _s = s;
        }

        /// <summary>Parses the whole file and returns its <c>objects</c> dictionary.</summary>
        /// <exception cref="FormatException">The text is not a property list with an objects dictionary.</exception>
        internal static Dictionary<string, PbxValue> ParseObjects(string pbxproj)
        {
            return ParseRoot(pbxproj).Entries["objects"].Entries;
        }

        /// <summary>Parses the whole file and returns its root dictionary, which has an objects dictionary.</summary>
        /// <exception cref="FormatException">The text is not a property list with an objects dictionary.</exception>
        internal static PbxValue ParseRoot(string pbxproj)
        {
            var parser = new PbxParser(pbxproj);
            PbxValue root = parser.ParseValue();
            parser.SkipTrivia();
            if (parser._i != parser._s.Length)
            {
                throw parser.Error("unexpected text after the root dictionary");
            }

            PbxValue objects;
            if (root.Entries == null || !root.Entries.TryGetValue("objects", out objects) || objects.Entries == null)
            {
                throw new FormatException("project.pbxproj has no objects dictionary");
            }

            return root;
        }

        private FormatException Error(string message)
        {
            return new FormatException(string.Format(CultureInfo.InvariantCulture,
                "project.pbxproj: {0} at offset {1}", message, _i));
        }

        private void SkipTrivia()
        {
            while (_i < _s.Length)
            {
                char c = _s[_i];
                if (char.IsWhiteSpace(c))
                {
                    _i++;
                }
                else if (c == '/' && _i + 1 < _s.Length && _s[_i + 1] == '*')
                {
                    int end = _s.IndexOf("*/", _i + 2, StringComparison.Ordinal);
                    if (end < 0)
                    {
                        throw Error("unterminated comment");
                    }

                    _i = end + 2;
                }
                else if (c == '/' && _i + 1 < _s.Length && _s[_i + 1] == '/')
                {
                    int end = _s.IndexOf('\n', _i);
                    _i = end < 0 ? _s.Length : end + 1;
                }
                else
                {
                    return;
                }
            }
        }

        private PbxValue ParseValue()
        {
            SkipTrivia();
            if (_i >= _s.Length)
            {
                throw Error("unexpected end of file");
            }

            switch (_s[_i])
            {
                case '{':
                    return ParseDictionary();
                case '(':
                    return ParseArray();
                default:
                    return ParseString();
            }
        }

        private PbxValue ParseDictionary()
        {
            var value = new PbxValue { Start = _i, Entries = new Dictionary<string, PbxValue>(StringComparer.Ordinal) };
            _i++;
            while (true)
            {
                SkipTrivia();
                if (_i >= _s.Length)
                {
                    throw Error("unterminated dictionary");
                }

                if (_s[_i] == '}')
                {
                    _i++;
                    break;
                }

                string key = ParseString().Text;
                Expect('=');
                PbxValue entry = ParseValue();
                Expect(';');
                value.Entries[key] = entry;
            }

            value.End = _i;
            return value;
        }

        private PbxValue ParseArray()
        {
            var value = new PbxValue { Start = _i, Items = new List<PbxValue>() };
            _i++;
            while (true)
            {
                SkipTrivia();
                if (_i >= _s.Length)
                {
                    throw Error("unterminated array");
                }

                if (_s[_i] == ')')
                {
                    _i++;
                    break;
                }

                value.Items.Add(ParseValue());
                SkipTrivia();
                value.TrailingComma = _i < _s.Length && _s[_i] == ',';
                if (value.TrailingComma)
                {
                    _i++;
                }
            }

            value.End = _i;
            return value;
        }

        private PbxValue ParseString()
        {
            SkipTrivia();
            int start = _i;
            if (_i < _s.Length && _s[_i] == '"')
            {
                var text = new StringBuilder();
                _i++;
                while (true)
                {
                    if (_i >= _s.Length)
                    {
                        throw Error("unterminated string");
                    }

                    char c = _s[_i++];
                    if (c == '"')
                    {
                        break;
                    }

                    if (c == '\\' && _i < _s.Length)
                    {
                        char escaped = _s[_i++];
                        text.Append(escaped == 'n' ? '\n' : escaped == 't' ? '\t' : escaped);
                    }
                    else
                    {
                        text.Append(c);
                    }
                }

                return new PbxValue { Text = text.ToString(), Start = start, End = _i };
            }

            while (_i < _s.Length)
            {
                char c = _s[_i];
                if (char.IsWhiteSpace(c) || c == '{' || c == '}' || c == '(' || c == ')' || c == ';' || c == ',' ||
                    c == '=' || c == '"' || (c == '/' && _i + 1 < _s.Length && _s[_i + 1] == '*'))
                {
                    break;
                }

                _i++;
            }

            if (_i == start)
            {
                throw Error("expected a value");
            }

            return new PbxValue { Text = _s.Substring(start, _i - start), Start = start, End = _i };
        }

        private void Expect(char c)
        {
            SkipTrivia();
            if (_i >= _s.Length || _s[_i] != c)
            {
                throw Error("expected '" + c + "'");
            }

            _i++;
        }
    }
}
