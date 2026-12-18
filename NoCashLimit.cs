using System.Collections.Generic;
using System.Numerics;
using System.Text;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Extensions;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(nocashlimit.NoCashLimitMod), "No Cash Limit", "1.0.0", "Bloonsmaster649")]
[assembly: MelonGame("Ninja Kiwi", "BloonsTD6")]

namespace nocashlimit
{
    public class NoCashLimitMod : BloonsTD6Mod
    {
        public static BigInteger SideWallet = 0;
        public const double SafeGameCash = 1_000_000_000;
        private static double lastSeenCash = 0;
        private static readonly List<TMP_Text> cashBoxes = new List<TMP_Text>();
        private static readonly string[] Suffixes = BuildSuffixList();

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

        public override void OnMatchStart()
        {
            SideWallet = 0;
            lastSeenCash = 0;
            cashBoxes.Clear();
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
            foreach (TMP_Text box in Object.FindObjectsOfType<TMP_Text>())
            {
                if (box == null || !box.gameObject.activeInHierarchy || string.IsNullOrEmpty(box.text))
                {
                    continue;
                }

                string digits = OnlyDigits(box.text);
                if (digits == "1000000000")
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
            if (InGame.instance == null)
            {
                cashBoxes.Clear();
                return;
            }

            double currentCash = InGame.instance.GetCash();
            double change = currentCash - lastSeenCash;

            if (change > 0)
            {
                SideWallet += new BigInteger(change);
            }
            else if (change < 0)
            {
                BigInteger spent = new BigInteger(-change);
                SideWallet = SideWallet >= spent ? SideWallet - spent : 0;
            }

            if (SideWallet >= new BigInteger(SafeGameCash))
            {
                InGame.instance.SetCash(SafeGameCash);
                lastSeenCash = SafeGameCash;
            }
            else
            {
                lastSeenCash = currentCash;
            }

            PaintCashLabel();
        }

        public override void OnLateUpdate()
        {
            if (InGame.instance != null)
            {
                PaintCashLabel();
            }
        }
    }
}
