// SPDX-License-Identifier: LGPL-3.0-or-later
// Copyright (c) 2020–2026 Michal Dengusiak & Jakub Ziolkowski and contributors

using SAM.Core;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace SAM.Tests
{
    /// <summary>
    /// Where a default resource is read from. The layout mirrors the machine on which installer v20261229.2
    /// failed: Documents\SAM\resources holds folders but none of the default files, SAM.Core is loaded from the
    /// Rhino package folder, which has no resources folder, and the installed copy is under %APPDATA%\SAM.
    /// Everything is built in a temporary folder.
    /// </summary>
    public sealed class ResourceFallbackTests : IDisposable
    {
        private readonly string root;
        private readonly string userSAMDirectory;
        private readonly string assemblyDirectory;
        private readonly string installedSAMDirectory;

        public ResourceFallbackTests()
        {
            root = Path.Combine(Path.GetTempPath(), "SAM.Tests", Guid.NewGuid().ToString("N"));
            userSAMDirectory = Path.Combine(root, "Documents", "SAM");
            assemblyDirectory = Path.Combine(root, "packages", "SAM", "1.0.0");
            installedSAMDirectory = Path.Combine(root, "AppData", "SAM");

            Directory.CreateDirectory(assemblyDirectory);
        }

        public void Dispose()
        {
            Directory.Delete(root, true);
        }

        private List<string> RootDirectories()
        {
            return Core.Query.ResourcesRootDirectories(userSAMDirectory, assemblyDirectory, installedSAMDirectory, "resources");
        }

        private static string Write(string directory, params string[] relativePath)
        {
            string path = Path.Combine(directory, Path.Combine(relativePath));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, path);

            return path;
        }

        private string Installed(params string[] relativePath) => Write(Path.Combine(installedSAMDirectory, "resources"), relativePath);

        private string User(params string[] relativePath) => Write(Path.Combine(userSAMDirectory, "resources"), relativePath);

        private void UserDirectory(params string[] relativePath)
        {
            Directory.CreateDirectory(Path.Combine(userSAMDirectory, "resources", Path.Combine(relativePath)));
        }

        [Fact]
        public void UserFolderWithoutTheFile_ResolvesTheInstalledFile()
        {
            string installed = Installed("Analytical", "SAM_ProfileLibrary.JSON");
            UserDirectory("Analytical");

            Assert.Equal(installed, Core.Query.ResourcesPath(RootDirectories(), "Analytical", "SAM_ProfileLibrary.JSON"));
        }

        [Fact]
        public void UsersOwnFile_WinsOverTheInstalledFile()
        {
            Installed("Analytical", "SAM_ProfileLibrary.JSON");
            string user = User("Analytical", "SAM_ProfileLibrary.JSON");

            Assert.Equal(user, Core.Query.ResourcesPath(RootDirectories(), "Analytical", "SAM_ProfileLibrary.JSON"));
        }

        [Fact]
        public void UsersOwnFile_LeavesTheOtherDefaultsInstalled()
        {
            Installed("Analytical", "SAM_ProfileLibrary.JSON");
            string installed = Installed("Analytical", "SAM_MaterialLibrary.JSON");
            User("Analytical", "SAM_ProfileLibrary.JSON");

            Assert.Equal(installed, Core.Query.ResourcesPath(RootDirectories(), "Analytical", "SAM_MaterialLibrary.JSON"));
        }

        [Fact]
        public void NoUserFolder_LoadedFromPackageFolder_ResolvesTheInstalledFile()
        {
            string installed = Installed("Analytical", "SAM_ProfileLibrary.JSON");

            Assert.Equal(installed, Core.Query.ResourcesPath(RootDirectories(), "Analytical", "SAM_ProfileLibrary.JSON"));
        }

        [Fact]
        public void FileBesideTheAssembly_WinsOverTheInstalledFile()
        {
            Installed("Analytical", "SAM_ProfileLibrary.JSON");
            string beside = Write(Path.Combine(assemblyDirectory, "resources"), "Analytical", "SAM_ProfileLibrary.JSON");

            Assert.Equal(beside, Core.Query.ResourcesPath(RootDirectories(), "Analytical", "SAM_ProfileLibrary.JSON"));
        }

        [Fact]
        public void FileNowhere_ReturnsAPathThatDoesNotExist()
        {
            UserDirectory("Analytical");

            string path = Core.Query.ResourcesPath(RootDirectories(), "Analytical", "SAM_ProfileLibrary.JSON");

            Assert.EndsWith("SAM_ProfileLibrary.JSON", path);
            Assert.False(File.Exists(path));
        }

        [Fact]
        public void UserTemplateFoldersWithoutFiles_DoNotHideTheInstalledTemplates()
        {
            string installed = Installed("Analytical", "templates", "RDS", "PDF_Print_RDS.xlsm");
            UserDirectory("Analytical", "templates", "RDS");

            string directory = Core.Query.ResourcesDirectory(RootDirectories(), Path.Combine("Analytical", "templates"));

            Assert.True(File.Exists(Path.Combine(directory, "RDS", "PDF_Print_RDS.xlsm")));
            Assert.Equal(installed, Path.Combine(directory, "RDS", "PDF_Print_RDS.xlsm"));
        }

        [Fact]
        public void UserTemplateFolderWithAFile_IsStillUsed()
        {
            Installed("Analytical", "templates", "AnalyticalModel", "Installed.json");
            string user = User("Analytical", "templates", "AnalyticalModel", "Mine.json");

            string directory = Core.Query.ResourcesDirectory(RootDirectories(), Path.Combine("Analytical", "templates", "AnalyticalModel"));

            Assert.Equal(Path.GetDirectoryName(user), directory);
        }

        [Fact]
        public void FolderWithNoFilesAnywhere_ResolvesTheFirstThatExists()
        {
            UserDirectory("Analytical");

            Assert.Equal(Path.Combine(userSAMDirectory, "resources", "Analytical"), Core.Query.ResourcesDirectory(RootDirectories(), "Analytical"));
        }

        [Fact]
        public void FolderNowhere_ResolvesBesideTheAssembly()
        {
            Assert.Equal(Path.Combine(assemblyDirectory, "resources", "Analytical"), Core.Query.ResourcesDirectory(RootDirectories(), "Analytical"));
        }

        [Fact]
        public void FilesOfAFolder_AreTheInstalledOnesWithTheUsersOwnInPlace()
        {
            Installed("Core", "SpecialCharacterMaps", "A.json");
            Installed("Core", "SpecialCharacterMaps", "B.json");
            string user = User("Core", "SpecialCharacterMaps", "B.json");

            List<string> paths = Core.Query.ResourcesFilePaths(RootDirectories(), Path.Combine("Core", "SpecialCharacterMaps"));

            Assert.Equal(new[] { "A.json", "B.json" }, paths.Select(Path.GetFileName).OrderBy(x => x));
            Assert.Contains(user, paths);
        }
    }
}
