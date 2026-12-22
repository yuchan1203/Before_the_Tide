using System;
using System.Collections.Generic;
using System.IO;
using BeforeTheTide.Data;
using UnityEditor;
using UnityEngine;

namespace BeforeTheTide.Editor
{
    public static class DesignDatabaseBuilder
    {
        public const string DataRoot = "Assets/03.Data";

        public static DesignDatabaseSO Build()
        {
            EnsureFolder(DataRoot);
            var balance = CreateOrLoadSO<BalanceConfigSO>(DataRoot + "/BalanceConfig.asset", so => so.Data = new BalanceData());
            var workers = BuildList<WorkerDefSO, WorkerData>("Workers", DefaultDesign.Workers(), w => w.Id, (so, w) => so.Data = w);
            var upgrades = BuildList<UpgradeDefSO, UpgradeData>("Upgrades", DefaultDesign.Upgrades(), u => u.Id, (so, u) => so.Data = u);
            var tides = BuildList<TideDefSO, TideData>("Tides", DefaultDesign.Tides(), t => $"Tide_{t.Tier + 1:00}", (so, t) => so.Data = t);

            return CreateOrLoadSO<DesignDatabaseSO>(DataRoot + "/DesignDatabase.asset", so =>
            {
                so.BalanceConfig = balance;
                so.Workers = workers;
                so.Upgrades = upgrades;
                so.Tides = tides;
            });
        }

        /// <summary>One asset per row of a design table. The folder is emptied first so removed rows leave nothing behind.</summary>
        private static List<TAsset> BuildList<TAsset, TData>(string folder, List<TData> rows, Func<TData, string> name, Action<TAsset, TData> fill) where TAsset : ScriptableObject
        {
            string path = $"{DataRoot}/{folder}";
            EnsureFolder(path);
            ClearFolderAssets(path);
            var list = new List<TAsset>(rows.Count);
            foreach (var row in rows)
                list.Add(CreateOrLoadSO<TAsset>($"{path}/{name(row)}.asset", so => fill(so, row)));
            return list;
        }

        private static void ClearFolderAssets(string folderPath)
        {
            if (!AssetDatabase.IsValidFolder(folderPath)) return;
            var guids = AssetDatabase.FindAssets("", new[] { folderPath });
            for (int i = 0; i < guids.Length; i++)
            {
                string p = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!string.IsNullOrEmpty(p)) AssetDatabase.DeleteAsset(p);
            }
        }

        internal static T CreateOrLoadSO<T>(string path, Action<T> init) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                if (File.Exists(path))
                    AssetDatabase.DeleteAsset(path);
                asset = ScriptableObject.CreateInstance<T>();
                init?.Invoke(asset);
                AssetDatabase.CreateAsset(asset, path);
                EditorUtility.SetDirty(asset);
                return asset;
            }
            init?.Invoke(asset);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        internal static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath)?.Replace("\\", "/");
            string name = Path.GetFileName(assetPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
