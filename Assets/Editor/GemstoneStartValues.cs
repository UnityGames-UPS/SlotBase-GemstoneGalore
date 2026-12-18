using TMPro;
using UnityEditor;
using UnityEngine;

// Gemstone > Layout > Apply Start Values
// What the player sees before the server data arrives: balance, total pay and the four jackpots
// read 0, and the win amount texts on the reels are hidden until a win shows them.
// Records Undo; save the scene with File > Save.
public static class GemstoneStartValues
{
    static readonly (string path, string text)[] Texts =
    {
        ("MainCanvas/BG/LandScapeObj/BottomBar/BlanceTxt", "BALANCE : 0.00"),
        ("MainCanvas/BG/LandScapeObj/BottomBar/BetAmountTxt", "0.00"),
        ("MainCanvas/BG/LandScapeObj/TOP/Left/Grand/JackPotPayOut", "0.00"),
        ("MainCanvas/BG/LandScapeObj/TOP/Left/Major/JackPotPayOut", "0.00"),
        ("MainCanvas/BG/LandScapeObj/TOP/Right/Minor/JackPotPayOut", "0.00"),
        ("MainCanvas/BG/LandScapeObj/TOP/Right/Mini/JackPotPayOut", "0.00"),
        ("MainCanvas/BG/PortraitObj/BottomBar/BalanceText", "BALANCE : 0.00"),
        ("MainCanvas/BG/PortraitObj/BottomBar/BetAmountTxt", "TOTAL PAY : 0.00"),
        ("MainCanvas/BG/PortraitObj/BottomBar/WinDisplay/WinTxt", "WIN 0.00"),
        ("MainCanvas/BG/PortraitObj/BottomBar/LineCountTxt", "0"),
        ("MainCanvas/BG/PortraitObj/Top/Title/Grand (1)/JackPotPayOut", "0.00"),
        ("MainCanvas/BG/PortraitObj/Top/Title/Major (1)/JackPotPayOut", "0.00"),
        ("MainCanvas/BG/PortraitObj/Top/Title/Minor (1)/JackPotPayOut", "0.00"),
        ("MainCanvas/BG/PortraitObj/Top/Title/Mini (1)/JackPotPayOut", "0.00"),
    };

    const string WinAmounts = "MainCanvas/BG/SlotBG/SlotObject/Winamounts";

    [MenuItem("Gemstone/Layout/Apply Start Values")]
    static void Apply()
    {
        int set = 0;
        foreach (var (path, text) in Texts)
        {
            var label = Find(path)?.GetComponent<TMP_Text>();
            if (label == null) { Debug.LogWarning("[StartValues] Not found: " + path); continue; }
            Undo.RecordObject(label, "Start values");
            label.text = text;
            set++;
        }

        int hidden = 0;
        Transform amounts = Find(WinAmounts);
        if (amounts != null)
        {
            foreach (Transform child in amounts)
            {
                var label = child.GetComponent<TMP_Text>();
                if (label != null) { Undo.RecordObject(label, "Start values"); label.text = ""; }
                Undo.RecordObject(child.gameObject, "Start values");
                child.gameObject.SetActive(false);
                hidden++;
            }
        }
        Debug.Log($"[StartValues] {set} texts set to 0, {hidden} win amount texts hidden. Save the scene with File > Save.");
    }

    static Transform Find(string path)
    {
        int slash = path.IndexOf('/');
        GameObject root = GameObject.Find("/" + path.Substring(0, slash));
        return root != null ? root.transform.Find(path.Substring(slash + 1)) : null;
    }
}
