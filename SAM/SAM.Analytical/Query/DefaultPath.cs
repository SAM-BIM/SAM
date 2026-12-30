// SPDX-License-Identifier: LGPL-3.0-or-later
// Copyright (c) 2020–2026 Michal Dengusiak & Jakub Ziolkowski and contributors

using SAM.Core;
using System.Reflection;

namespace SAM.Analytical
{
    public static partial class Query
    {
        public static string DefaultPath(this Setting setting, AnalyticalSettingParameter analyticalSettingParameter)
        {
            if (setting == null)
                return null;

            string fileName;
            if (!setting.TryGetValue(analyticalSettingParameter, out fileName) || string.IsNullOrWhiteSpace(fileName))
                return null;

            if (string.IsNullOrWhiteSpace(fileName))
                return null;

            return Core.Query.ResourcesPath(Assembly.GetExecutingAssembly(), fileName);
        }
    }
}
