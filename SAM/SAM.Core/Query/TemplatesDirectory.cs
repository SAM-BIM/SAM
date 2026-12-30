// SPDX-License-Identifier: LGPL-3.0-or-later
// Copyright (c) 2020–2026 Michal Dengusiak & Jakub Ziolkowski and contributors

using System;
using System.Collections.Generic;
using System.Reflection;

namespace SAM.Core
{
    public static partial class Query
    {
        public static string TemplatesDirectory(Assembly assembly)
        {
            return TemplatesDirectory(assembly, null);
        }

        public static string TemplatesDirectory<T>(bool includeTypeDirectory = true)
        {
            Type type = typeof(T);

            return TemplatesDirectory(type.Assembly, includeTypeDirectory ? type.Name : null);
        }

        private static string TemplatesDirectory(Assembly assembly, string typeDirectoryName)
        {
            string relativeDirectory = AssemblyDirectoryName(assembly);
            if (string.IsNullOrWhiteSpace(relativeDirectory))
            {
                return null;
            }

            string templatesDirectoryName = ActiveSetting.Setting.GetValue<string>(CoreSettingParameter.TemplatesDirectoryName);
            if (string.IsNullOrWhiteSpace(templatesDirectoryName))
            {
                return null;
            }

            List<string> rootDirectories = ResourcesRootDirectories(ActiveSetting.Setting);
            if (rootDirectories == null)
            {
                return null;
            }

            relativeDirectory = System.IO.Path.Combine(relativeDirectory, templatesDirectoryName);
            if (!string.IsNullOrEmpty(typeDirectoryName))
            {
                relativeDirectory = System.IO.Path.Combine(relativeDirectory, typeDirectoryName);
            }

            return ResourcesDirectory(rootDirectories, relativeDirectory);
        }
    }
}
