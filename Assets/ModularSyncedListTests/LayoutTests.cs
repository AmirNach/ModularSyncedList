using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace ModularSyncedList.Tests
{
    // Tests for the layout topic (concept.md section 1, "Name and code layout").
    public class LayoutTests
    {
        // The parts of an .asmdef file this test reads. JsonUtility fills them by name.
        [Serializable]
        private class AssemblyDefinitionFile
        {
            public string name;
            public string[] references;
            public string[] precompiledReferences;
        }

        private const string ModuleAssemblyPath = "ModularSyncedList/ModularSyncedList.asmdef";

        // Copying Assets/ModularSyncedList/ into another project must bring no tests:
        // the module assembly references neither the test assembly nor any test framework.
        [Test]
        public void ModuleAssembly_DoesNotReferenceTests()
        {
            AssemblyDefinitionFile moduleAssembly = readAssemblyDefinition(ModuleAssemblyPath);

            Assert.AreEqual("ModularSyncedList", moduleAssembly.name);

            foreach (string reference in moduleAssembly.references)
            {
                Assert.IsFalse(reference.Contains("Tests"), "The module references a test assembly: " + reference);
                Assert.IsFalse(reference.Contains("TestRunner"), "The module references the test runner: " + reference);
            }

            foreach (string precompiledReference in moduleAssembly.precompiledReferences)
            {
                Assert.IsFalse(precompiledReference.Contains("nunit"), "The module references NUnit: " + precompiledReference);
            }
        }

        private static AssemblyDefinitionFile readAssemblyDefinition(string pathInsideAssets)
        {
            string fullPath = Path.Combine(Application.dataPath, pathInsideAssets);
            Assert.IsTrue(File.Exists(fullPath), "Missing file: " + fullPath);

            string json = File.ReadAllText(fullPath);
            AssemblyDefinitionFile assemblyDefinition = JsonUtility.FromJson<AssemblyDefinitionFile>(json);

            if (assemblyDefinition.references == null)
            {
                assemblyDefinition.references = new string[0];
            }
            if (assemblyDefinition.precompiledReferences == null)
            {
                assemblyDefinition.precompiledReferences = new string[0];
            }
            return assemblyDefinition;
        }
    }
}
