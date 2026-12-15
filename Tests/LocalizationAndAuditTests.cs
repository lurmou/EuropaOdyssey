using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml.Linq;
using Xunit;

namespace EuropaOdyssey.Tests
{
    public class LocalizationAndAuditTests
    {
        private static string FindRepoRoot()
        {
            string dir = AppContext.BaseDirectory;
            while (!string.IsNullOrEmpty(dir))
            {
                if (File.Exists(Path.Combine(dir, "filelist.xml")))
                {
                    return dir;
                }
                dir = Path.GetDirectoryName(dir) ?? string.Empty;
            }
            throw new DirectoryNotFoundException("Could not locate EuropaOdyssey repo root from test base directory.");
        }

        [Fact]
        public void LocalizationFiles_HaveExactKeyParity()
        {
            string root = FindRepoRoot();
            var zhDoc = XDocument.Load(Path.Combine(root, "Content", "Texts", "ChineseSimplified.xml"));
            var enDoc = XDocument.Load(Path.Combine(root, "Content", "Texts", "English.xml"));

            var zhKeys = zhDoc.Root!.Elements().Select(e => e.Name.LocalName).OrderBy(k => k).ToList();
            var enKeys = enDoc.Root!.Elements().Select(e => e.Name.LocalName).OrderBy(k => k).ToList();

            Assert.NotEmpty(zhKeys);
            Assert.Equal(zhKeys, enKeys);
        }

        [Fact]
        public void ContentXml_ContainsZeroOverrideElements()
        {
            string root = FindRepoRoot();
            foreach (string file in Directory.EnumerateFiles(root, "*.xml", SearchOption.AllDirectories))
            {
                if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") ||
                    file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
                {
                    continue;
                }
                if (Path.GetFileName(file).Equals("PluginInfo.xml", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var doc = XDocument.Load(file);
                bool hasOverride = doc.Descendants().Any(e => e.Name.LocalName.Equals("Override", StringComparison.OrdinalIgnoreCase));
                Assert.False(hasOverride, $"Forbidden <Override> found in {file}");
            }
        }

        [Fact]
        public void ServerAssembly_HasZeroClientUiOrGraphicsTypeRefs()
        {
            string root = FindRepoRoot();
            string serverDll = Path.Combine(root, "bin", "Server", "EuropaOdyssey.Server.dll");
            Assert.True(File.Exists(serverDll), $"Expected Server DLL at {serverDll}");

            string[] forbidden =
            {
                "GUIFrame", "GUILayoutGroup", "GUITextBlock", "GUIButton", "GUIListBox", "GUIScrollBar",
                "GUITickBox", "GUITextBox", "SpriteBatch", "GraphicsDevice", "VertexBuffer",
                "BasicEffect", "RasterizerState", "LevelRenderer", "Keyboard", "Mouse"
            };

            using var stream = File.OpenRead(serverDll);
            using var peReader = new PEReader(stream);
            MetadataReader mdReader = peReader.GetMetadataReader();

            var violations = new List<string>();
            foreach (TypeReferenceHandle handle in mdReader.TypeReferences)
            {
                TypeReference tr = mdReader.GetTypeReference(handle);
                string ns = mdReader.GetString(tr.Namespace);
                string name = mdReader.GetString(tr.Name);
                string fullName = string.IsNullOrEmpty(ns) ? name : $"{ns}.{name}";

                if (forbidden.Contains(name) || fullName.StartsWith("Microsoft.Xna.Framework.Input.", StringComparison.Ordinal))
                {
                    violations.Add(fullName);
                }
            }

            Assert.Empty(violations);
        }
    }
}
