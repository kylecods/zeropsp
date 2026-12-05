using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;

using FluentAssertions;

using Xunit;

namespace ZeroPsp.Tools.Tests
{
    public sealed class BuildPipelineTests
    {
        #region Public Methods

        [Fact]
        public void ZeroPspBuildPropsTargetsAndVfpuAsm_GateVfpuAndAvoidEarlyEvaluatedProperties()
        {
            string repoRoot = FindRepoRoot();
            string propsPath = Path.Combine(repoRoot, "src", "ZeroPsp.Build", "build", "ZeroPsp.Build.props");
            string targetsPath = Path.Combine(repoRoot, "src", "ZeroPsp.Build", "build", "ZeroPsp.Build.targets");
            string vfpuPath = Path.Combine(repoRoot, "src", "ZeroPsp.Build", "build", "vfpu_math.s");

            XDocument propsDoc = XDocument.Load(propsPath);
            string propsText = File.ReadAllText(propsPath);
            propsText.Should().NotContain("$(IntermediateOutputPath)");
            propsText.Should().NotContain("$(AssemblyName)");
            propsText.Should().NotContain("$(Configuration)");

            string enableVfpuDefault = propsDoc.Descendants("ZeroPspEnableVfpu").Single().Value;
            enableVfpuDefault.Should().Be("false");

            XDocument targetsDoc = XDocument.Load(targetsPath);
            XElement compileTarget = targetsDoc.Descendants("Target")
                .Single(static e => (string?)e.Attribute("Name") == "ZeroPspCompileNative");

            XElement vfpuExec = compileTarget.Elements("Exec")
                .Single(static e => ((string?)e.Attribute("Command"))?.Contains("ZeroPspVfpuMathPath", StringComparison.Ordinal) == true);
            ((string?)vfpuExec.Attribute("Condition")).Should().Be("'$(ZeroPspEnableVfpu)' == 'true' and Exists('$(ZeroPspVfpuMathPath)')");

            XElement linkTarget = targetsDoc.Descendants("Target")
                .Single(static e => (string?)e.Attribute("Name") == "ZeroPspLinkElf");
            XElement vfpuLibInclude = linkTarget.Descendants("_ZeroPspObjectFiles")
                .Single(static e => (string?)e.Attribute("Include") == "$(ZeroPspVfpuLibPath)");
            ((string?)vfpuLibInclude.Attribute("Condition")).Should().Be("'$(ZeroPspVfpuLibPath)' != '' and Exists('$(ZeroPspVfpuLibPath)')");

            string vfpuAsm = File.ReadAllText(vfpuPath);
            vfpuAsm.Should().Contain("beqz $t1, 1f");
            vfpuAsm.Should().Contain("sw $zero, 0($a0)");
        }

        #endregion

        #region Private Methods

        private static string FindRepoRoot()
        {
            DirectoryInfo? current = new(AppContext.BaseDirectory);

            while (current is not null)
            {
                if (File.Exists(Path.Combine(current.FullName, "ZeroPsp.slnx")))
                {
                    return current.FullName;
                }

                current = current.Parent;
            }

            throw new DirectoryNotFoundException("Could not locate ZeroPsp.slnx from test base directory.");
        }

        #endregion
    }
}
