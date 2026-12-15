using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

// TESTING ONLY - safe to delete this file (and its .meta) when testing is done.
// In Play mode, pick a result from Gemstone > Test, then press Spin.
// The next spin(s) use a made-up result instead of asking the server, so the
// bonus, big win, scatter and wild presentations can be checked on demand.
// Balances shown during a test are made up too; the real balance returns on the next normal spin.
public static class GemstoneTestSpins
{
    enum Mode { None, FreeGames, FreeGamesRetrigger, BigWin, ScatterWin, WildWin }

    static Mode mode = Mode.None;
    static int freeLeft;
    static int freeSpinNumber;
    static bool retriggerDone;
    static double fakeBalance = -1;
    const int Multiplier = 3;
    const int FreeGames = 6;

    [MenuItem("Gemstone/Test/Next Spin - Free Games (6 games, x3)")] static void T1() => Arm(Mode.FreeGames);
    [MenuItem("Gemstone/Test/Next Spin - Free Games with Retrigger")] static void T2() => Arm(Mode.FreeGamesRetrigger);
    [MenuItem("Gemstone/Test/Next Spin - Big Win")] static void T3() => Arm(Mode.BigWin);
    [MenuItem("Gemstone/Test/Next Spin - Scatter Win")] static void T4() => Arm(Mode.ScatterWin);
    [MenuItem("Gemstone/Test/Next Spin - Wild Win")] static void T5() => Arm(Mode.WildWin);
    [MenuItem("Gemstone/Test/Cancel Test")] static void T6() { mode = Mode.None; Debug.Log("[Test] Cancelled. Spins go to the server again."); }

    static void Arm(Mode m)
    {
        if (!EditorApplication.isPlaying) { Debug.LogError("[Test] Press Play first, then choose a test."); return; }
        mode = m; freeLeft = 0; freeSpinNumber = 0; retriggerDone = false; fakeBalance = -1;
        Debug.Log($"[Test] {m} armed. Press Spin.");
    }

    // Called by SocketIOManager.SendSpinRequest (editor only). Returns a fake result JSON, or null for a real spin.
    public static string TakePending(bool isFreeSpin, int betIndex)
    {
        if (mode == Mode.None) return null;
        double lineBet = LineBet(betIndex);
        double totalBet = lineBet * 20;
        if (fakeBalance < 0) fakeBalance = CurrentBalance();

        string json;
        switch (mode)
        {
            case Mode.FreeGames:
            case Mode.FreeGamesRetrigger:
                json = isFreeSpin ? FreeSpin(lineBet) : Trigger(totalBet);
                break;
            case Mode.BigWin:
                json = BigWin(lineBet, totalBet); mode = Mode.None; break;
            case Mode.ScatterWin:
                json = ScatterWin(totalBet); mode = Mode.None; break;
            default:
                json = WildWin(lineBet, totalBet); mode = Mode.None; break;
        }
        Debug.Log("[Test] Fake result: " + json);
        return json;
    }

    // ---------- results ----------

    static string Trigger(double totalBet)
    {
        freeLeft = FreeGames;
        fakeBalance -= totalBet;
        // 3 Bonus symbols (11) on reels 1, 3, 5.
        string[,] m = Filler();
        m[0, 0] = "11"; m[1, 2] = "11"; m[2, 4] = "11";
        return Result(m, 0, 0, "[]", FreeGame(false, freeLeft, true, FreeGames));
    }

    static string FreeSpin(double lineBet)
    {
        freeSpinNumber++;
        string[,] m = Filler();
        bool retrigger = mode == Mode.FreeGamesRetrigger && !retriggerDone && freeSpinNumber == 2;
        freeLeft--;

        if (retrigger)
        {
            retriggerDone = true;
            freeLeft += FreeGames;
            m[0, 1] = "11"; m[1, 3] = "11"; m[2, 0] = "11";
            return Result(m, 0, 0, "[]", FreeGame(true, freeLeft, true, FreeGames));
        }

        string wins = "[]";
        double win = 0;
        if (freeSpinNumber % 2 == 1)
        {
            // 3 Orange gems on the middle row (payline 1), x3 free games multiplier.
            m[1, 0] = "7"; m[1, 1] = "7"; m[1, 2] = "7";
            win = 10 * lineBet * Multiplier;
            wins = Win(0, m, 1, win, false);
        }
        fakeBalance += win;
        bool last = freeLeft <= 0;
        if (last) mode = Mode.None;
        return Result(m, win, 0, wins, FreeGame(true, Mathf.Max(0, freeLeft), false, 0));
    }

    static string BigWin(double lineBet, double totalBet)
    {
        // Red gems on all three rows: paylines 1, 2, 3 each pay 5 x Red.
        string[,] m = Filler();
        for (int c = 0; c < 5; c++) { m[0, c] = "8"; m[1, c] = "8"; m[2, c] = "8"; }
        double each = 300 * lineBet;
        string wins = "[" + Win(0, m, 1, each, false).Trim('[', ']') + "," + Win(1, m, 0, each, false).Trim('[', ']') + "," + Win(2, m, 2, each, false).Trim('[', ']') + "]";
        fakeBalance += -totalBet + each * 3;
        return Result(m, each * 3, 0, wins, FreeGame(false, 0, false, 0));
    }

    static string ScatterWin(double totalBet)
    {
        string[,] m = Filler();
        m[0, 1] = "10"; m[2, 2] = "10"; m[1, 4] = "10";
        double win = 2 * totalBet;
        fakeBalance += -totalBet + win;
        return Result(m, win, win, "[]", FreeGame(false, 0, false, 0));
    }

    static string WildWin(double lineBet, double totalBet)
    {
        // Blue, Wild, Blue, Blue on the middle row = 4 Blue gems, doubled by the Wild.
        string[,] m = Filler();
        m[1, 0] = "5"; m[1, 1] = "9"; m[1, 2] = "5"; m[1, 3] = "5";
        double win = 40 * lineBet * 2;
        fakeBalance += -totalBet + win;
        return Result(m, win, 0, Win(0, m, 1, win, true), FreeGame(false, 0, false, 0));
    }

    // ---------- helpers ----------

    // Low symbols in a pattern that makes no wins by itself.
    static string[,] Filler()
    {
        string[,] rows =
        {
            { "0", "3", "1", "4", "2" },
            { "2", "4", "0", "3", "1" },
            { "1", "0", "4", "2", "3" },
        };
        return (string[,])rows.Clone();
    }

    static string Win(int line, string[,] m, int row, double amount, bool wild)
    {
        var sb = new StringBuilder("[{\"line\":").Append(line).Append(",\"symbols\":[");
        for (int c = 0; c < 5; c++) sb.Append(c > 0 ? "," : "").Append('"').Append(m[row, c]).Append('"');
        sb.Append("],\"amount\":").Append(N(amount)).Append(",\"usedWild\":").Append(wild ? "true" : "false").Append("}]");
        return sb.ToString();
    }

    static string FreeGame(bool isFree, int remaining, bool triggered, int awarded) =>
        "{\"isFreeSpin\":" + (isFree ? "true" : "false") +
        ",\"freeSpinsRemaining\":" + remaining +
        ",\"freeGameMultiplier\":" + (isFree || triggered ? Multiplier : 1) +
        ",\"triggered\":" + (triggered ? "true" : "false") +
        ",\"spinsAwarded\":" + awarded +
        ",\"pick\":null,\"pickPhase\":\"none\",\"pickSlotCount\":6}";

    static string Result(string[,] m, double win, double scatterWin, string wins, string freeGame)
    {
        var sb = new StringBuilder("{\"success\":true,\"matrix\":[");
        for (int r = 0; r < 3; r++)
        {
            sb.Append(r > 0 ? ",[" : "[");
            for (int c = 0; c < 5; c++) sb.Append(c > 0 ? "," : "").Append('"').Append(m[r, c]).Append('"');
            sb.Append(']');
        }
        sb.Append("],\"id\":\"ResultData\",\"payload\":{\"winAmount\":").Append(N(win))
          .Append(",\"scatterWin\":").Append(N(scatterWin))
          .Append(",\"wins\":").Append(wins)
          .Append(",\"freeGame\":").Append(freeGame)
          .Append("},\"player\":{\"balance\":").Append(N(fakeBalance)).Append("}}");
        return sb.ToString();
    }

    static string N(double v) => System.Math.Round(v, 2).ToString("0.##", CultureInfo.InvariantCulture);

    static object GameManagerInstance()
    {
        var type = System.Type.GetType("GameManager, Assembly-CSharp");
        return type != null ? Object.FindFirstObjectByType(type) : null;
    }

    static double CurrentBalance()
    {
        var gm = GameManagerInstance();
        var pd = gm?.GetType().GetField("playerData", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(gm);
        var bal = pd?.GetType().GetField("balance")?.GetValue(pd);
        return bal is double d ? d : 1000;
    }

    static double LineBet(int betIndex)
    {
        var gm = GameManagerInstance();
        var cfg = gm?.GetType().GetField("gameConfig", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(gm);
        var bets = cfg?.GetType().GetField("availableBets")?.GetValue(cfg) as List<double>;
        return bets != null && betIndex >= 0 && betIndex < bets.Count ? bets[betIndex] : 0.01;
    }
}
