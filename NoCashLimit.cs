using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Extensions;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppTMPro;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;

[assembly: MelonInfo(typeof(nocashlimit.NoCashLimitMod), "No cash limit", "1.0.1", "Bloonmaster649")]
[assembly: MelonGame("Ninja Kiwi", "BloonsTD6")]

namespace nocashlimit
{
    public class NoCashLimitMod : BloonsTD6Mod
    {
        public static BigInteger SideWallet = 0;
        public const double SafeGameCash = 1_000_000_000;
        private static double lastSeenCash = 0;
        private static bool loadedForThisMatch = false;
        private static bool playerSpentThisMatch = false;
        private static BigInteger lastSavedWallet = -1;
        private static string? lastSavePath = null;
        private static float nextSaveTime = 0f;
        private static readonly List<TMP_Text> cashBoxes = new List<TMP_Text>();
        private static readonly string[] Suffixes = BuildSuffixList();
        private static readonly string SaveFolder = Path.Combine(MelonEnvironment.ModsDirectory, "NoCashLimitSaves");

        private static string[] BuildSuffixList()
        {
            string[] ones = { "", "U", "D", "T", "Qa", "Qi", "Sx", "Sp", "Oc", "No" };
            string[] tens = { "", "Dc", "Vg", "Tg", "Qag", "Qig", "Sxg", "Spg", "Ocg", "Nog" };

            List<string> list = new List<string>
            {
                "B", "T", "Qa", "Qi", "Sx", "Sp", "Oc", "No"
            };

            for (int t = 1; t <= 9; t++)
            {
                for (int o = 0; o <= 9; o++)
                {
                    list.Add(ones[o] + tens[t]);
                }
            }

            list.Add("Ce");
            list.Add("UCe");
            return list.ToArray();
        }

        public override void OnApplicationStart()
        {
            MelonLogger.Msg($"[No cash limit] SaveFolder = {SaveFolder}");
        }

        private static string? GetReadyMapName()
        {
            string? mapName = InGame.instance?.bridge?.GetMapName();
            if (string.IsNullOrWhiteSpace(mapName))
            {
                return null;
            }

            foreach (char bad in Path.GetInvalidFileNameChars())
            {
                mapName = mapName.Replace(bad, '_');
            }

            return mapName;
        }

        private static string? GetSaveFilePath()
        {
            string? mapName = GetReadyMapName();
            if (mapName != null)
            {
                lastSavePath = Path.Combine(SaveFolder, mapName + ".txt");
            }

            return lastSavePath;
        }

        private static void SaveWallet(bool force = false)
        {
            if (!loadedForThisMatch || SideWallet == lastSavedWallet)
            {
                return;
            }

            bool labelChanged = lastSavedWallet < 0 || FormatShortCash(SideWallet) != FormatShortCash(lastSavedWallet);
            if (!force && !labelChanged && Time.realtimeSinceStartup < nextSaveTime)
            {
                return;
            }

            string? path = GetSaveFilePath();
            if (path == null)
            {
                return;
            }

            try
            {
                if (!playerSpentThisMatch && File.Exists(path)
                    && BigInteger.TryParse(File.ReadAllText(path).Trim(), out BigInteger diskValue)
                    && diskValue > SideWallet)
                {
                    SideWallet = diskValue;
                    lastSavedWallet = diskValue;
                    MelonLogger.Msg($"[PROTECTED] Kept larger save {FormatShortCash(diskValue)} <- {path}");
                    return;
                }

                Directory.CreateDirectory(SaveFolder);
                File.WriteAllText(path, SideWallet.ToString());
                lastSavedWallet = SideWallet;
                nextSaveTime = Time.realtimeSinceStartup + 1f;
                MelonLogger.Msg($"[SAVED OK] {FormatShortCash(SideWallet)} -> {path}");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[SAVE FAILED] {ex.Message}");
            }
        }

        public override void OnMatchEnd()
        {
            if (SideWallet >= new BigInteger(SafeGameCash))
            {
                SaveWallet(true);
            }

            SideWallet = 0;
            lastSeenCash = 0;
            loadedForThisMatch = false;
            playerSpentThisMatch = false;
            lastSavedWallet = -1;
            lastSavePath = null;
            nextSaveTime = 0f;
            cashBoxes.Clear();
        }

        public override void OnApplicationQuit()
        {
            if (SideWallet >= new BigInteger(SafeGameCash))
            {
                SaveWallet(true);
            }
        }

        public static string FormatShortCash(BigInteger amount)
        {
            if (amount < 1_000_000_000)
            {
                return amount.ToString();
            }

            BigInteger step = 100_000_000;
            int index = 0;

            while (index < Suffixes.Length - 1 && amount >= step * 10_000)
            {
                step *= 1_000;
                index++;
            }

            BigInteger tenths = amount / step;
            return (tenths / 10) + "." + (tenths % 10) + Suffixes[index];
        }

        private static string OnlyDigits(string text)
        {
            StringBuilder digits = new StringBuilder();
            foreach (char c in text)
            {
                if (char.IsDigit(c))
                {
                    digits.Append(c);
                }
            }

            return digits.ToString();
        }

        private static void FindAllCashBoxes()
        {
            cashBoxes.Clear();
            foreach (TMP_Text box in UnityEngine.Object.FindObjectsOfType<TMP_Text>())
            {
                if (box == null || !box.gameObject.activeInHierarchy || string.IsNullOrEmpty(box.text))
                {
                    continue;
                }

                string digits = OnlyDigits(box.text);
                if (digits == "1000000000" || digits.StartsWith("1000000000"))
                {
                    cashBoxes.Add(box);
                }
            }
        }

        private static void PaintCashLabel()
        {
            if (SideWallet < 1_000_000_000)
            {
                return;
            }

            if (cashBoxes.Count == 0)
            {
                FindAllCashBoxes();
            }

            string label = FormatShortCash(SideWallet);
            for (int i = cashBoxes.Count - 1; i >= 0; i--)
            {
                TMP_Text box = cashBoxes[i];
                if (box == null || !box.gameObject.activeInHierarchy)
                {
                    cashBoxes.RemoveAt(i);
                    continue;
                }

                if (box.text != label)
                {
                    box.text = label;
                }
            }
        }

        public override void OnUpdate()
        {
            if (InGame.instance == null || InGame.instance.bridge == null || InGame.instance.bridge.simulation == null)
            {
                cashBoxes.Clear();
                return;
            }

            double currentCash = InGame.instance.GetCash();

            if (!loadedForThisMatch)
            {
                string? path = GetSaveFilePath();
                if (path == null || currentCash <= 0)
                {
                    return;
                }

                loadedForThisMatch = true;
                bool exists = File.Exists(path);
                MelonLogger.Msg($"[ENTER] currentCash={currentCash}, exists={exists}, path={path}");

                if (currentCash >= 900_000_000 && exists)
                {
                    if (BigInteger.TryParse(File.ReadAllText(path).Trim(), out BigInteger saved))
                    {
                        SideWallet = saved;
                        InGame.instance.SetCash(SafeGameCash);
                        lastSeenCash = SafeGameCash;
                        lastSavedWallet = saved;
                        MelonLogger.Msg($"[LOADED OK] {FormatShortCash(SideWallet)} <- {path}");
                        PaintCashLabel();
                        return;
                    }
                }
            }

            if (lastSeenCash >= SafeGameCash && currentCash < 100_000)
            {
                return;
            }

            double change = currentCash - lastSeenCash;

            if (change > 0)
            {
                SideWallet += new BigInteger(change);
            }
            else if (change < 0)
            {
                if (change <= -100_000_000)
                {
                    return;
                }

                BigInteger spent = new BigInteger(-change);
                SideWallet = SideWallet >= spent ? SideWallet - spent : 0;
                playerSpentThisMatch = true;
            }

            if (SideWallet >= new BigInteger(SafeGameCash))
            {
                InGame.instance.SetCash(SafeGameCash);
                lastSeenCash = SafeGameCash;
                SaveWallet();
            }
            else
            {
                lastSeenCash = currentCash;
            }

            PaintCashLabel();
        }

        public override void OnLateUpdate()
        {
            if (InGame.instance != null && InGame.instance.bridge != null)
            {
                PaintCashLabel();
            }
        }
    }
}
