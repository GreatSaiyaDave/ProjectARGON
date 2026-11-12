using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using WRLDZ.UI;
using WRLDZ.UI.MenuV6;
using WRLDZ.UI.Shell;
using DuelCin = WRLDZ.Presentation.ArInteraction.PreDuelCinematic;

namespace WRLDZ.EditorTools
{
    /// <summary>
    /// The menu build's verify step (BUILD_PLAN §5.5, P1a):
    /// <list type="bullet">
    /// <item><b>WRLDZ → Menus → Play Main Menu</b>: one Play straight into <c>Assets/Scenes/MainMenu.unity</c>
    /// (EditorSceneManager.playModeStartScene, cleared again when Play ends), so nobody sits through the boot.</item>
    /// <item><see cref="StartSession"/>: ONE scripted Play session (every Play entry reloads the domain here): the
    /// 1920×1080 still at a frozen 2.8 s with a rect dump, P1b's hover / press / voice stills (the page's own state
    /// shots), the route table of every control, a 10 s frame sequence of the idle (30 fps, written by this tool), the
    /// 1080×2340 v6 first cut with its stills and routes, the 1080×2340 legacy fallback (MenuV6Stage.ForceLegacy) and its
    /// routes (v6 == legacy on every shared control, both plans), then WORLD MAP → the Overworld. It restores the owner's Game view size and leaves Play. It writes <c>outDir/session.done</c> or
    /// <c>outDir/session.failed</c> when Play has ended (ueval.py capture polls for them).</item>
    /// </list>
    /// Every file is written synchronously on the main thread to an absolute path outside the project (never under
    /// Assets/; ProjectWorkingDirectoryGuard). No account is created: a logged-out session goes to Boot and fails.
    /// </summary>
    [InitializeOnLoad]
    public static class MenuV6Capture
    {
        const string MainMenuScene = "Assets/Scenes/MainMenu.unity";
        const string K = "WRLDZ.MenuV6Capture.";
        const string KOneShot = K + "OneShotStartScene";
        const string KActive = K + "Active";
        const string KPhase = K + "Phase";
        const string KOut = K + "Out";
        const string KStarted = K + "Started";
        const string KStartTime = K + "StartTime";
        const string KRunStart = K + "RunStart";
        const string KResult = K + "Result";
        const string KPrevSize = K + "PrevSizeIndex";
        const string KAdded = K + "AddedSizes";
        const double WatchdogSeconds = 480.0;

        /// <summary>P5: the session's budget (P5 adds the dread / smoke stills, the 17 s pop-scan sequences and the
        /// Profiler window to the P3 + P4 shots; ueval.py capture waits 900 s).</summary>
        static double Watchdog(string phase) =>
            string.IsNullOrEmpty(phase) ? WatchdogSeconds :
            phase.StartsWith("p8") || phase.StartsWith("p9") ? 1500.0 :   // P8 / P9 / P9e: + the A/B frames and the FD steps (budget_<phase>.json)
            phase.StartsWith("p5") || phase.StartsWith("p6") || phase.StartsWith("p7") ? 840.0 :
            phase.StartsWith("q1") ? 900.0 : phase.StartsWith("q2") ? 1200.0 :   // Q1: + the universe stills and the transition frames
            // Q9n and every later q9 phase (Run()'s own dispatch test: they all run Q9nShots): + the boot (Genesis, title, TOUCH,
            // every account step) and the deck hall with its sheets, both plans, universe on and off (~8 min)
            phase.StartsWith("q9") && string.CompareOrdinal(phase, "q9n") >= 0 ? 2700.0 :
            phase.StartsWith("q5c") || phase.StartsWith("q5d") || phase.StartsWith("q5e") || phase.StartsWith("q6") || phase.StartsWith("q7") || phase.StartsWith("q8") ||
            phase.StartsWith("q9") ? 1800.0 :   // Q5c: + the bag sequence (opening, pockets, dive, close) in both layouts; Q9a: + every universe sheet, both plans
            phase.StartsWith("q3") || phase.StartsWith("q4") || phase.StartsWith("q5") || phase.StartsWith("q6") || phase.StartsWith("q7") ? 1500.0 : WatchdogSeconds;   // Q3: + the 14 s idle sequence, every piece lit, the eye flash
        const string RunnerName = "MenuV6CaptureRunner";

        static MenuV6Capture()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
        }

        // ------------------------------------------------------------------ the one-shot Play item

        [MenuItem("WRLDZ/Menus/Play Main Menu")]
        public static void PlayMainMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorUtility.scriptCompilationFailed)
            {
                // Unity refuses Play with compile errors; setting the start scene now would leave it set for his next Play
                Debug.LogError("[WRLDZ MenuV6Capture] fix the compile errors first (Play cannot start)");
                return;
            }

            if (!SetStartScene(out var why))
            {
                Debug.LogError("[WRLDZ MenuV6Capture] " + why);
                return;
            }

            EditorApplication.EnterPlaymode();
        }

        [MenuItem("WRLDZ/Menus/Play Main Menu", true)]
        static bool PlayMainMenuValidate() => !EditorApplication.isPlayingOrWillChangePlaymode;

        static bool SetStartScene(out string why)
        {
            why = null;
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuScene);
            if (scene == null)
            {
                why = MainMenuScene + " not found";
                return false;
            }

            EditorSceneManager.playModeStartScene = scene;
            SessionState.SetBool(KOneShot, true);
            return true;
        }

        // ------------------------------------------------------------------ the capture session

        /// <summary>Start the one Play session of a landing (Pipeline eval contract: StartSession(string, string)).</summary>
        public static void StartSession(string phase, string outDir)
        {
            string err = null;
            try
            {
                outDir = Path.GetFullPath(outDir ?? "");
                var project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                if (string.IsNullOrEmpty(outDir) || !Path.IsPathRooted(outDir))
                    err = "outDir must be an absolute path";
                else if ((outDir + Path.DirectorySeparatorChar).StartsWith(project + Path.DirectorySeparatorChar,
                             StringComparison.Ordinal))
                    err = "outDir must be outside the project (never under Assets/)";
                if (err == null)
                {
                    Directory.CreateDirectory(outDir);
                    foreach (var f in new[] { "session.done", "session.failed", "session.json" })
                        if (File.Exists(Path.Combine(outDir, f))) File.Delete(Path.Combine(outDir, f));
                }
            }
            catch (Exception ex)
            {
                err = "outDir: " + ex.Message;
            }

            if (err == null && EditorApplication.isPlayingOrWillChangePlaymode) err = "the Editor is already in Play mode";
            if (err == null && EditorUtility.scriptCompilationFailed) err = "the Editor has compile errors (Play cannot start)";
            if (err == null && !SetStartScene(out var why)) err = why;
            if (err != null)
            {
                Debug.LogError("[WRLDZ MenuV6Capture] " + err);
                TryWrite(outDir, "session.failed", err + "\n");
                return;
            }

            SessionState.SetBool(KActive, true);
            SessionState.SetString(KPhase, phase ?? "");
            SessionState.SetString(KOut, outDir);
            SessionState.SetBool(KStarted, false);
            SessionState.SetString(KResult, "");
            SessionState.SetString(KAdded, "");
            SessionState.SetFloat(KStartTime, (float)EditorApplication.timeSinceStartup);
            SessionState.SetInt(KPrevSize, GameViewSizer.SelectedIndex());
            Debug.Log("[WRLDZ MenuV6Capture] session " + phase + " → " + outDir + " (one Play session)");
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayModeChanged(PlayModeStateChange s)
        {
            if (s == PlayModeStateChange.EnteredPlayMode) TrySpawn();
            if (s != PlayModeStateChange.EnteredEditMode) return;
            // belt and braces: nothing of the session stays in the owner's edit-mode scene
            for (var guard = 0; guard < 4; guard++)
            {
                var left = GameObject.Find(RunnerName);
                if (left == null) break;
                UnityEngine.Object.DestroyImmediate(left);
            }

            if (SessionState.GetBool(KOneShot, false))
            {
                EditorSceneManager.playModeStartScene = null;
                SessionState.EraseBool(KOneShot);
            }

            if (SessionState.GetBool(KActive, false)) Finish();
        }

        static void Poll()
        {
            if (!SessionState.GetBool(KActive, false)) return;
            // Play never started: refused outright (compile errors), or requested and stuck pending (a modal dialog, an
            // Editor throttled in the background: isPlayingOrWillChangePlaymode stays true while isPlaying stays false).
            // Either way end the session and cancel the pending entry, so the capture can never start later, unasked,
            // in front of the owner. A script compile before entering Play does not count against the wait.
            var waited = EditorApplication.timeSinceStartup - SessionState.GetFloat(KStartTime, 0f);
            var pending = EditorApplication.isPlayingOrWillChangePlaymode;
            if (!EditorApplication.isPlaying && !SessionState.GetBool(KStarted, false) && !EditorApplication.isCompiling &&
                waited > (pending ? 180.0 : 90.0))
            {
                SessionState.SetString(KResult, "fail: Play mode did not start within " + (int)waited + " s" +
                                                 (pending ? " (entry was pending; cancelled)" : ""));
                if (pending) EditorApplication.ExitPlaymode();
                Finish();
                return;
            }

            if (EditorApplication.isPlaying)
            {
                TrySpawn();
                // the session's own budget starts when the runner starts (the Play-entry reload is the watchdog above)
                var t0 = SessionState.GetFloat(KRunStart, SessionState.GetFloat(KStartTime, 0f));
                var wd = Watchdog(SessionState.GetString(KPhase, ""));
                if (EditorApplication.timeSinceStartup - t0 > wd && string.IsNullOrEmpty(SessionState.GetString(KResult, "")))
                {
                    SessionState.SetString(KResult, "fail: watchdog (" + wd + " s) — the session stalled");
                    MenuV6FrameDebug.Abort("watchdog");
                    EditorApplication.ExitPlaymode();
                }
            }
        }

        static void TrySpawn()
        {
            if (!SessionState.GetBool(KActive, false) || SessionState.GetBool(KStarted, false)) return;
            if (!EditorApplication.isPlaying) return;
            SessionState.SetBool(KStarted, true);
            SessionState.SetFloat(KRunStart, (float)EditorApplication.timeSinceStartup);
            // DontDestroyOnLoad alone carries it through WORLD MAP's scene load; no HideFlags.DontSave (an object with
            // DontSave is never cleaned up for you and could outlive Play)
            var go = new GameObject(RunnerName);
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<MenuV6CaptureRunner>().Begin(SessionState.GetString(KPhase, ""),
                SessionState.GetString(KOut, ""));
        }

        internal static void RunnerDone(string result)
        {
            SessionState.SetString(KResult, result ?? "fail: no result");
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            };
        }

        /// <summary>Q9c: seconds left before this session's watchdog (the duel block skips a pass that would not fit).</summary>
        internal static float SessionLeft(string phase)
        {
            var t0 = SessionState.GetFloat(KRunStart, SessionState.GetFloat(KStartTime, 0f));
            return (float)(Watchdog(phase) - (EditorApplication.timeSinceStartup - t0));
        }

        internal static void NoteAddedSize(int totalIndex)
        {
            var s = SessionState.GetString(KAdded, "");
            SessionState.SetString(KAdded, s.Length == 0 ? totalIndex.ToString() : s + "," + totalIndex);
        }

        static void Finish()
        {
            // P7: a session cut short in the title's "held" pass must not leave every cel layer held in edit mode (leaving
            // Play does not reload the domain)
            CelSmokeVariants.ForceNotReady = false;
            // P8: a session cut short must not leave the Frame Debugger on (or Play paused), nor a P8 switch off
            MenuV6FrameDebug.Abort("the capture session ended");
            MenuV6Perf.SetAll(true);
            // Q9n: a session cut short in the boot's TOUCH must not hand the owner's next menu build a disassembly or a title
            // handoff (one-shot flags the capture sets; leaving Play keeps statics)
            DuelDiskMenuUI.DisassembleFromMap = false;
            MenuEntry.SetColdOpen();
            var outDir = SessionState.GetString(KOut, "");
            var result = SessionState.GetString(KResult, "");
            var notes = new StringBuilder();
            try
            {
                // restore the owner's size first (it was recorded before any size was added, so its index is below every
                // added one and stays valid), then remove the custom sizes this session added (highest index first), so
                // the Game view never points at a removed entry
                var prev = SessionState.GetInt(KPrevSize, -1);
                if (prev >= 0 && !GameViewSizer.Select(prev)) notes.AppendLine("could not restore game view size #" + prev);

                var added = SessionState.GetString(KAdded, "");
                if (added.Length > 0)
                {
                    var idx = new List<int>();
                    foreach (var p in added.Split(','))
                        if (int.TryParse(p, out var i)) idx.Add(i);
                    idx.Sort();
                    idx.Reverse();
                    foreach (var i in idx)
                        if (!GameViewSizer.RemoveCustom(i)) notes.AppendLine("could not remove custom game view size #" + i);
                }
            }
            catch (Exception ex)
            {
                notes.AppendLine("restore: " + ex.Message);
            }

            // Play never ran (the watchdog above): EnteredEditMode will not come, so clear the one-shot start scene here,
            // or the owner's next own Play would open the main menu instead of his scene
            if (!EditorApplication.isPlaying && SessionState.GetBool(KOneShot, false))
            {
                EditorSceneManager.playModeStartScene = null;
                SessionState.EraseBool(KOneShot);
            }

            if (string.IsNullOrEmpty(result)) result = "fail: Play mode ended before the session finished";
            var ok = result.StartsWith("ok", StringComparison.Ordinal);
            TryWrite(outDir, ok ? "session.done" : "session.failed", result + "\n" + notes);
            foreach (var k in new[] { KActive, KStarted })
                SessionState.EraseBool(k);
            foreach (var k in new[] { KPhase, KOut, KResult, KAdded })
                SessionState.EraseString(k);
            SessionState.EraseInt(KPrevSize);
            SessionState.EraseFloat(KStartTime);
            SessionState.EraseFloat(KRunStart);
            Debug.Log("[WRLDZ MenuV6Capture] " + (ok ? "done" : "FAILED") + ": " + result);
        }

        static void TryWrite(string dir, string name, string text)
        {
            try
            {
                if (string.IsNullOrEmpty(dir)) return;
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, name), text ?? "");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WRLDZ MenuV6Capture] could not write " + name + ": " + ex.Message);
            }
        }
    }

    /// <summary>The Play-mode half of a capture session (a coroutine on a DontSave object).</summary>
    public sealed class MenuV6CaptureRunner : MonoBehaviour
    {
        string _phase, _out;
        readonly StringBuilder _json = new();
        readonly List<string> _notes = new();
        readonly List<string> _shots = new();
        bool _first = true;

        public void Begin(string phase, string outDir)
        {
            _phase = phase;
            _out = outDir;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            // Q1: the existing shots and routes judge the Stone with instant navigation; only Q1Shots turns the universe on
            PuzzleMenu.ForceOff = true;
            var ok = true;
            string fail = null;
            var routesV6 = new SortedDictionary<string, string>();
            var routesLegacy = new SortedDictionary<string, string>();

            // 1. the main menu (MainMenuBootstrap builds it; a logged-out session goes to Boot)
            DuelDiskMenuUI menu = null;
            var t0 = Time.realtimeSinceStartup;
            while (menu == null && Time.realtimeSinceStartup - t0 < 20f)
            {
                menu = FindAnyObjectByType<DuelDiskMenuUI>();
                yield return null;
            }

            if (menu == null)
            {
                Finish(false, SceneManager.GetActiveScene().name == "Boot"
                    ? "no session: MainMenuBootstrap returned to Boot (log in once from Boot; this tool creates no account)"
                    : "the main menu did not appear within 20 s (scene " + SceneManager.GetActiveScene().name + ")");
                yield break;
            }

            var screen0 = Screen.width + "x" + Screen.height;
            var routesPort = new SortedDictionary<string, string>();

            // 2. landscape 1920×1080: still at a frozen 2.8 s, rects, the hover / press / voice stills (P1b), routes, the
            //    10 s idle sequence
            yield return SetSize(1920, 1080);
            menu = Rebuild();
            yield return Wait(1.4f);
            if (!menu.IsMenuV6)
            {
                ok = false;
                fail = "1920x1080 built the legacy menu: " + MenuV6Stage.WhyNot(MenuAspect.Current);
            }

            MenuV6Clock.Freeze(2.8f);
            yield return null;
            yield return new WaitForEndOfFrame();
            Shot("land_1920x1080_t2.8", 1);
            Rects("land_1920x1080_t2.8", menu);
            Rigs("land", menu);
            yield return States("land", menu);
            yield return Routes(menu, routesV6);

            menu = Rebuild();   // routes may leave a sheet behind: start the recording from a clean build
            yield return Wait(1.4f);
            var seq = Path.Combine(_out, "idle_10s");
            Directory.CreateDirectory(seq);
            const int fps = 30;
            for (var i = 0; i < 10 * fps; i++)
            {
                MenuV6Clock.Freeze(i / (float)fps);
                yield return null;
                yield return new WaitForEndOfFrame();
                Frame(Path.Combine(seq, "f" + i.ToString("000") + ".jpg"));
            }

            MenuV6Clock.Unfreeze();

            // 3. portrait 1080×2340: the v6 first cut (P1b) at a frozen 2.8 s, its rects, states and routes; then today's
            //    legacy menu (the fallback, reached with the test-only ForceLegacy) and its routes
            yield return SetSize(1080, 2340);
            menu = Rebuild();
            yield return Wait(1.4f);
            if (!menu.IsMenuV6)
            {
                ok = false;
                fail = (fail == null ? "" : fail + "; ") + "1080x2340 built the legacy menu: " + MenuV6Stage.WhyNot(MenuAspect.Current);
            }

            MenuV6Clock.Freeze(2.8f);
            yield return null;
            yield return new WaitForEndOfFrame();
            Shot("port_1080x2340_t2.8", 1);
            Rects("port_1080x2340_t2.8", menu);
            Rigs("port", menu);
            yield return States("port", menu);
            yield return Routes(menu, routesPort);
            MenuV6Clock.Unfreeze();

            MenuV6Stage.ForceLegacy = true;
            try
            {
                menu = Rebuild();
            }
            finally
            {
                MenuV6Stage.ForceLegacy = false;
            }

            yield return Wait(1.4f);
            if (menu.IsMenuV6)
            {
                ok = false;
                fail = (fail == null ? "" : fail + "; ") + "the forced legacy build took the v6 path";
            }

            yield return null;
            yield return new WaitForEndOfFrame();
            Shot("port_1080x2340_legacy", 1);
            Rects("port_1080x2340_legacy", menu);
            yield return Routes(menu, routesLegacy);

            var same = new List<string>();
            var differ = new List<string>();
            foreach (var (label, table) in new[] { ("land", routesV6), ("port", routesPort) })
                foreach (var kv in table)
                {
                    if (!routesLegacy.TryGetValue(kv.Key, out var leg)) continue;
                    // P3: a recess opens its ledger sheet first; its CTA is the route legacy takes at once ("sheet X → Y")
                    var arrow = kv.Value.LastIndexOf(" → ", StringComparison.Ordinal);
                    var v6 = arrow >= 0 ? kv.Value.Substring(arrow + 3) : kv.Value;
                    if (leg == v6) same.Add(label + " " + kv.Key + ": " + kv.Value);
                    else differ.Add(label + " " + kv.Key + ": " + kv.Value + " vs legacy " + leg);
                }

            if (differ.Count > 0)
            {
                ok = false;
                fail = (fail == null ? "" : fail + "; ") + "routes differ: " + string.Join(" | ", differ);
            }

            // P2 (BUILD_PLAN §6 P2 verify): the title stills, the boot handoff stills + a 30 fps handoff sequence (hrpop.py),
            // and the cold open, both plans. P3 shoots them again: P3 fixes the P2 landing's defects (the carve rim at handoff
            // u 1.7-1.95, the cold open at .3 / .9, TOUCH / the credit line, the video -> title cut)
            if (!string.IsNullOrEmpty(_phase) && (_phase.StartsWith("p2") || _phase.StartsWith("p3")))
                yield return P2Shots();
            // P3 (BUILD_PLAN §6 P3 verify): the Stone's sheets at fixed sheet times, both plans, and the false door over an overlay
            if (!string.IsNullOrEmpty(_phase) && (_phase.StartsWith("p3") || _phase.StartsWith("p4") || _phase.StartsWith("p5") || _phase.StartsWith("p6")))
                yield return P3Shots();
            // P4 (BUILD_PLAN §6 P4 verify): the offering hall, both plans (P5: again, through the DECK route: the P4 landing's
            // capture found no overlay shell). P6: again (the deck select, the inspect art, the +1 flight, the tabs, the search)
            if (!string.IsNullOrEmpty(_phase) && (_phase.StartsWith("p4") || _phase.StartsWith("p5") || _phase.StartsWith("p6") || _phase.StartsWith("p7") || _phase.StartsWith("p8") ||
                                                  _phase.StartsWith("p9")))
                yield return P4Shots();
            // P5 (BUILD_PLAN §6 P5 verify): the dread ladder, the live smoke, the title's fog, the safe area, Battery Saver,
            // the pop-scan sequences and the Profiler's batch count, both plans. P6: again (the portrait sky-lid, the title fog)
            if (!string.IsNullOrEmpty(_phase) && (_phase.StartsWith("p5") || _phase.StartsWith("p6")))
                yield return P5Shots();
            // P6: the batch budget before / after in this one session (P5's structure vs P6's, same frames: budget_p6.json)
            if (!string.IsNullOrEmpty(_phase) && _phase.StartsWith("p6"))
                yield return P6Budget();
            // P7: the touch-ups (P4Shots above shoot the deck select's rows): the story beat's sky-lid and the title's fog with
            // its variant states and a pure-cyan pixel count, both plans
            if (!string.IsNullOrEmpty(_phase) && (_phase.StartsWith("p7") || _phase.StartsWith("p8") || _phase.StartsWith("p9")))
                yield return P7Shots();
            // P8 (PERF_PLAN steps 0-3): the same frozen frames with the draw-call work off / step by step / on, each with the
            // Profiler's counters, the Game view's statistics and (off / on) the Frame Debugger's per-draw list: budget_p8.json
            // + p8_<layout>_<frame>_<mode>.png for the A/B diff (unity_build/tools/p8_ab.py). P9: again, and the deck's inspect
            // sheet and +1 flight join the A/B (p9_*.png, budget_p9.json; p9/tools/p9_ab.py). P9e: the same deck frames in three
            // modes (p9e_*.png, budget_p9e.json; p9e/tools/p9e_ab.py)
            if (!string.IsNullOrEmpty(_phase) && (_phase.StartsWith("p8") || _phase.StartsWith("p9")))
                yield return P8Session();

            // Q1 (2026-11-01, the universe + the puzzle menu): the idle across the constellation loop, a hovered piece, the
            // assemble-and-flash frame-stepped out and back (q1_trans_land/*.jpg, 30 fps), the DUEL choice opened through the
            // puzzle and the way back, both plans
            if (!string.IsNullOrEmpty(_phase) && (_phase.StartsWith("q1") || _phase.StartsWith("q2") || _phase.StartsWith("q3") ||
                                                  _phase.StartsWith("q4") || _phase.StartsWith("q5") || _phase.StartsWith("q6") ||
                                                  _phase.StartsWith("q7")))
                yield return Q1Shots();
            // Q3 (2026-11-01, the Tesla cracks, the constellation lanes, the staggered turning pieces with floating titles, the
            // aura, the bag's fade, the eye flash): stills, a 14 s idle sequence (q3_idle_land/*.jpg, 15 fps), every piece lit,
            // the transition out and back (q3_trans_land/*.jpg, 30 fps) with the flash's centre and the bag / label alphas
            if (!string.IsNullOrEmpty(_phase) && (_phase.StartsWith("q3") || _phase.StartsWith("q4") || _phase.StartsWith("q5") ||
                                                  _phase.StartsWith("q6") || _phase.StartsWith("q7")))
                yield return Q3Shots();
            // Q4a: each piece opens its screen in one tap (a still 2.2 s after the tap: past the flash)
            if (!string.IsNullOrEmpty(_phase) && (_phase.StartsWith("q4") || _phase.StartsWith("q5") || _phase.StartsWith("q6") ||
                                                  _phase.StartsWith("q7")))
                yield return Q4Shots();
            // Q7: no floating piece reaches his eye over three minutes of menu time; the Ring is gone (both plans)
            if (!string.IsNullOrEmpty(_phase) && _phase.StartsWith("q7"))
                yield return Q7Checks();
            // Q9a (owner 2026-11-10: "Work on upgrading the remaining menus to be consistent with the new style"): every
            // universe sheet the hub opens, their popups, the Tear prompt, CHOOSE YOUR DUEL, FOLD and the menu's status line,
            // both plans (q9_<lay>_<screen>.png + rects). WORLD MAP and the map shots below still run (q9 >= q7, q5d, q8)
            if (!string.IsNullOrEmpty(_phase) && _phase.StartsWith("q9"))
                yield return Q9Shots();
            // Q9l (owner 2026-11-12: "Improve the UI of the backpack. It has visual glitches."): the 3D bag's sequence again
            if (!string.IsNullOrEmpty(_phase) && _phase.StartsWith("q9l"))
                yield return Q9lBag();
            // Q9m (owner 2026-11-12: "The character customization menus needs an upgrade and polish as well."): PROFILE and
            // CUSTOMIZE, every category and tab, both plans, with each word's fit
            if (!string.IsNullOrEmpty(_phase) && _phase.StartsWith("q9m"))
                yield return Q9mShots();
            // Q9n (owner 2026-11-12, "yes": the universe look on the boot title, the account cascade and the DECK hall): the boot
            // from a real BootFlowUI (the Genesis handover, the title idle, TOUCH -> menu, the cold open, every account /
            // onboarding step) and the deck hall with its sheets, both plans, universe on and off (the Stone), each still with
            // .rects.json + .fit.json. Before WORLD MAP (it leaves the scene); later fix phases (q9o, q9p, ...) keep the shots
            if (!string.IsNullOrEmpty(_phase) && _phase.StartsWith("q9") && string.CompareOrdinal(_phase, "q9n") >= 0)
                yield return Q9nShots();
            // Q2 (2026-11-01, the 3D bag): the icon, the open (frame-stepped: q2_bag_<lay>/*.jpg), the case, a selected sleeve
            // box / deck box / the Artifact box, the close, both plans
            if (!string.IsNullOrEmpty(_phase) && _phase.StartsWith("q2"))
                yield return Q2Shots();

            // 4. WORLD MAP last: it leaves the scene
            // Q7: the menu -> map transition as the owner sees it: from the universe (the shipped state; the session's Stone
            // default has no puzzle, so WORLD MAP would load the map at once), the clock running
            var q7 = !string.IsNullOrEmpty(_phase) && _phase.StartsWith("q") && string.CompareOrdinal(_phase, "q7") >= 0;
            var universe = q7 ? UniverseOn.Begin() : default;
            yield return SetSize(1920, 1080);
            menu = Rebuild();
            yield return Wait(q7 ? 1.6f : 1.0f);
            var map = Find(menu.MenuCanvas, "Hero");   // Q6a: the centre door is WORLD MAP (owner, via Grok 2026-11-04)
            if (map == null) map = Find(menu.MenuCanvas, "MapBack");
            var mapRoute = "missing";
            if (map != null)
            {
                // Q7: the assemble and the flash in real time, then the sky descent's beats held one by one
                if (q7)
                {
                    var rig = menu.Stone != null ? menu.Stone.Puzzle : null;
                    _notes.Add("q7: WORLD MAP tapped from " + (rig == null ? "the Stone (no puzzle rig: the map loads at once)"
                        : "the universe (rig " + rig.Current + (rig.CanTransition ? ", can transition" : ", CANNOT transition") + ")"));
                    MenuV6Clock.Unfreeze();
                }

                Click(map.gameObject);
                if (q7) yield return Q7Descent();
                var tm = Time.realtimeSinceStartup;
                while (SceneManager.GetActiveScene().name != "Overworld" && Time.realtimeSinceStartup - tm < 15f)
                    yield return null;
                mapRoute = "scene " + SceneManager.GetActiveScene().name;
            }

            // Q5d's first map shot is the dock the Stone's session built: back to the Stone default, the map's HUD rebuilt under it
            if (q7)
            {
                universe.Dispose();
                if (mapRoute == "scene Overworld") RebuildOverworld();
            }

            routesV6["MapBack"] = mapRoute;
            if (mapRoute != "scene Overworld")
            {
                ok = false;
                fail = (fail == null ? "" : fail + "; ") + "WORLD MAP → " + mapRoute;
            }

            // Q5d: the map's HUD (+ its Eye) in this same session; WORLD MAP has just loaded the Overworld
            if (mapRoute == "scene Overworld" && !string.IsNullOrEmpty(_phase) && _phase.StartsWith("q") &&
                string.CompareOrdinal(_phase, "q5d") >= 0)
            {
                yield return Q5dMapShots();
                if (_mapFail != null)
                {
                    ok = false;
                    fail = (fail == null ? "" : fail + "; ") + _mapFail;
                }
            }

            // Q9c (owner 2026-11-10: "Be sure to include preduel and duel UI."): DUEL SETUP, the pre-duel beats and the duel's own
            // UI in lab duels (q9d_<lay>_<screen>.png). Last: it leaves the menu for DuelSlice. Its failures are notes only
            if (!string.IsNullOrEmpty(_phase) && _phase.StartsWith("q9") && string.CompareOrdinal(_phase, "q9c") >= 0)
                yield return Q9DuelShots();

            // 5. session.json, then leave Play
            var j = new StringBuilder();
            j.Append("{\n  \"phase\": ").Append(Q(_phase)).Append(",\n  \"unity\": ").Append(Q(Application.unityVersion));
            j.Append(",\n  \"screenAtStart\": ").Append(Q(screen0));
            j.Append(",\n  \"shots\": [").Append(string.Join(", ", _shots.ConvertAll(Q))).Append("]");
            j.Append(",\n  \"recording\": {\"dir\": ").Append(Q(seq)).Append(", \"fps\": ").Append(fps)
                .Append(", \"t0\": 0, \"t1\": 10, \"scale\": 0.5, \"format\": \"jpg\"}");
            j.Append(",\n  \"routesV6\": ").Append(Map(routesV6));
            j.Append(",\n  \"routesV6Port\": ").Append(Map(routesPort));
            j.Append(",\n  \"rigs\": ").Append(Map(_rigs));
            j.Append(",\n  \"routesLegacy\": ").Append(Map(routesLegacy));
            j.Append(",\n  \"routesSame\": [").Append(string.Join(", ", same.ConvertAll(Q))).Append("]");
            j.Append(",\n  \"notes\": [").Append(string.Join(", ", _notes.ConvertAll(Q))).Append("]");
            j.Append(",\n  \"result\": ").Append(Q(ok ? "ok" : "fail: " + fail)).Append("\n}\n");
            try { File.WriteAllText(Path.Combine(_out, "session.json"), j.ToString()); }
            catch (Exception ex) { _notes.Add("session.json: " + ex.Message); }
            Finish(ok, fail);
        }

        /// <summary>Q7b: the universe on (PuzzleMenu.ForceOff false, the shipped state) for one block of shots, and the
        /// session's own setting back when the block ends. Run() starts the session on the Stone (ForceOff true): a block that
        /// judges the puzzle menu without this measures the Stone, which has no puzzle (q7 06:47: "no puzzle rig", and WORLD
        /// MAP loaded the map at once).</summary>
        struct UniverseOn : IDisposable
        {
            bool _armed, _was;

            public static UniverseOn Begin()
            {
                var s = new UniverseOn { _armed = true, _was = PuzzleMenu.ForceOff };
                PuzzleMenu.ForceOff = false;
                return s;
            }

            public void Dispose()
            {
                if (!_armed) return;
                _armed = false;
                PuzzleMenu.ForceOff = _was;
                MenuV6Clock.Unfreeze();
            }
        }

        /// <summary>Q7: the floating pieces never reach his eye (menu time 0..180 s, every 1 s, both plans: expected 0) and no
        /// Ring node is left showing; a still per plan with the eye open.</summary>
        IEnumerator Q7Checks()
        {
            using (UniverseOn.Begin())
            {
                var e = Q7ChecksBody();
                while (e.MoveNext()) yield return e.Current;
            }
        }

        IEnumerator Q7ChecksBody()
        {
            foreach (var (w, h, lay) in new[] { (1920, 1080, "land"), (1080, 2340, "port") })
            {
                yield return SetSize(w, h);
                var menu = Rebuild();
                yield return Wait(1.6f);
                var stone = menu != null ? menu.Stone : null;
                var rig = stone != null ? stone.Puzzle : null;
                if (rig == null)
                {
                    _notes.Add("q7 " + lay + ": no puzzle rig");
                    continue;
                }

                // the loops' arithmetic, then the pieces as drawn (their meshes projected through the rig's camera) against
                // the eye itself and against the whole kept zone (the breach + margin)
                int arith = 0, eyeHits = 0, eyeBoxes = 0, zoneHits = 0;
                float eyeWorst = 0f, zoneWorst = 0f, eyeWorstT = 0f;
                var eye = PuzzleMenu.EyeRect(stone.Layout);
                for (var t = 0f; t <= 180f; t += 1f)
                {
                    if (rig.FloatsInKeepClear(t) > 0) arith++;
                    rig.PoseAt(t);
                    var n = rig.DrawnFloatsOver(eye, out var ew, out var eb);
                    eyeHits += n;
                    eyeBoxes += eb;
                    if (ew > eyeWorst)
                    {
                        eyeWorst = ew;
                        eyeWorstT = t;
                    }

                    zoneHits += rig.DrawnFloatsOver(rig.KeepClear, out var zw, out _);
                    zoneWorst = Mathf.Max(zoneWorst, zw);
                }

                var shown = new List<string>();
                foreach (var tr in menu.MenuCanvas.GetComponentsInChildren<Transform>(false))
                    if (tr != null && PuzzleMenu.IsRingNode(tr.name))
                        shown.Add(tr.name);
                var I = CultureInfo.InvariantCulture;
                _notes.Add("q7 " + lay + ": eye " + eye + ", kept zone " + rig.KeepClear + "; over 0..180 s (1 s steps, " +
                           rig.PieceCount + " pieces): loop arithmetic in the zone " + arith + " samples; drawn pieces over the eye " +
                           eyeHits + " (deepest " + eyeWorst.ToString("0.0", I) + " px at t " + eyeWorstT.ToString("0", I) +
                           "; projected boxes touching it " + eyeBoxes + "), over the kept zone " + zoneHits + " (deepest " +
                           zoneWorst.ToString("0.0", I) + " px); Ring nodes showing: " + (shown.Count == 0 ? "none" : string.Join(", ", shown)));
                foreach (var t in new[] { 9f, 38f, 61f })
                {
                    MenuV6Clock.Freeze(t);
                    yield return null;
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Shot("q7_" + lay + "_idle_t" + t.ToString("0", CultureInfo.InvariantCulture), 1);
                }

                MenuV6Clock.Unfreeze();
            }
        }

        /// <summary>Q7: WORLD MAP has just been tapped (the clock running): the assemble at .45 / .85 s, then, once the map has
        /// loaded and settled under the white, the sky descent's timeline held at its beats (q7_land_descent_t*.png), then let
        /// go to its end.</summary>
        IEnumerator Q7Descent()
        {
            var I = CultureInfo.InvariantCulture;
            var t0 = Time.realtimeSinceStartup;
            foreach (var at in new[] { .45f, .85f })
            {
                while (Time.realtimeSinceStartup - t0 < at && !SkyDescent.Running) yield return null;
                yield return new WaitForEndOfFrame();
                Shot("q7_land_descent_asm" + at.ToString("0.00", I), 1);
            }

            var tw = Time.realtimeSinceStartup;
            while (!SkyDescent.Started && Time.realtimeSinceStartup - tw < 20f) yield return null;
            if (!SkyDescent.Started)
            {
                _notes.Add("q7: the sky descent never started (running " + SkyDescent.Running + ", scene " +
                           SceneManager.GetActiveScene().name + ")");
                yield break;
            }

            _notes.Add("q7: the sky descent started " + (Time.realtimeSinceStartup - t0).ToString("0.00", I) +
                       " s after the tap (the map loaded under the white)");
            try
            {
                foreach (var t in new[] { 0f, .18f, .35f, .6f, .9f, 1.1f, 1.25f, 1.4f, 1.55f, 1.7f, 1.85f, 2.0f, 2.2f })
                {
                    SkyDescent.ScrubT = t;
                    yield return null;
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Shot("q7_land_descent_t" + t.ToString("0.00", I), 1);
                }
            }
            finally
            {
                SkyDescent.ScrubT = float.NaN;
            }

            tw = Time.realtimeSinceStartup;
            while (SkyDescent.Running && Time.realtimeSinceStartup - tw < 10f) yield return null;
            _notes.Add("q7: the sky descent " + (SkyDescent.Running ? "is STILL running after 10 s" : "ended"));
        }

        // ------------------------------------------------------------------ Q9a: every universe sheet

        /// <summary>Q9a (owner 2026-11-10: "Work on upgrading the remaining menus to be consistent with the new style"): on the
        /// universe (PuzzleMenu.ForceOff false), at 1920×1080 and 1080×2340, each sheet the hub opens through the menu's own
        /// OpenHubOverlay (as the q5b step), shot once it has settled, with its popups (the ARTIFACTS inspect, CREDITS, the PvAI
        /// scan create); then the Tear prompt, CHOOSE YOUR DUEL, FOLD and the menu with its status line
        /// (q9_&lt;lay&gt;_&lt;screen&gt;.png + .rects.json, and a residue line per sheet in the notes). A step that throws is
        /// noted and closed; the next one starts from a fresh build.</summary>
        IEnumerator Q9Shots()
        {
            using (UniverseOn.Begin())
            {
                var e = Q9Step("q9", Q9ShotsBody());
                while (e.MoveNext()) yield return e.Current;
            }

            Q9Close();
        }

        /// <summary>Q9a: the hub's sheets in the survey's order, each with its shot's screen name.</summary>
        static readonly (MenuId id, string screen)[] Q9Sheets =
        {
            (MenuId.Inventory, "bag"), (MenuId.Artifacts, "artifacts"), (MenuId.Challenges, "challenges"),
            (MenuId.StorySeason, "story"), (MenuId.Bazaar, "bazaar"), (MenuId.Settings, "settings"),
            (MenuId.ArDuelCreate, "opponent"), (MenuId.ArDuelPvpCreate, "pvp_create"), (MenuId.Tournament, "tourney"),
            (MenuId.TomeRaid, "tome"), (MenuId.Trade, "trade")
        };

        const BindingFlags Q9Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        IEnumerator Q9ShotsBody()
        {
            var open = typeof(DuelDiskMenuUI).GetMethod("OpenHubOverlay", Q9Any, null, new[] { typeof(MenuId) }, null);
            if (open == null) _notes.Add("q9: no DuelDiskMenuUI.OpenHubOverlay(MenuId): no hub sheet shots");
            foreach (var (w, h, lay) in new[] { (1920, 1080, "land"), (1080, 2340, "port") })
            {
                yield return SetSize(w, h);
                if (open != null)
                    foreach (var (id, screen) in Q9Sheets)
                    {
                        yield return Q9Step("q9 " + lay + " " + screen, Q9Sheet(open, id, lay, screen));
                        Q9Close();
                    }

                yield return Q9Step("q9 " + lay + " tearprompt", Q9Tear(lay));
                Q9Close();
                yield return Q9Step("q9 " + lay + " duelchoice", Q9DuelChoice(lay));
                Q9Close();
                yield return Q9Step("q9 " + lay + " fold", Q9Fold(lay));
                Q9Close();
                yield return Q9Step("q9 " + lay + " menu", Q9Menu(lay));
                Q9Close();
            }
        }

        /// <summary>Q9a: one hub sheet from a fresh build (through the puzzle: the flash, then the sheet's own entrance), and its
        /// popup where it has one.</summary>
        IEnumerator Q9Sheet(MethodInfo open, MenuId id, string lay, string screen)
        {
            var menu = Rebuild();
            yield return Wait(2.4f);
            yield return Q9Compiled();
            open.Invoke(menu, new object[] { id });
            yield return Wait(2.8f);
            var host = menu.HubShell != null ? menu.HubShell.ModalHost : null;
            var name = "q9_" + lay + "_" + screen;
            _notes.Add(name + ": " + (host != null && host.childCount > 0 ? Q9Probe(host) : "NO sheet under the hub shell"));
            yield return ShotEof(name);
            if (host == null) yield break;
            Rects(name, host);

            if (id == MenuId.Artifacts)
            {
                var face = Q9FirstArtifact(host);
                if (face == null)
                {
                    _notes.Add(name + ": no artifact face to inspect (an empty box?)");
                    yield break;
                }

                face.onClick.Invoke();
                yield return Wait(1.0f);
                var inspect = Find(host, "Inspect");
                _notes.Add(name + "_inspect (" + face.name + "): " +
                           (inspect != null && inspect.gameObject.activeInHierarchy ? Q9Probe(inspect) : "NO Inspect popup"));
                yield return ShotEof(name + "_inspect");
                Rects(name + "_inspect", host);
            }
            else if (id == MenuId.Settings)
            {
                var row = Q9Row(host, SheetCredits.RowLabel);
                if (row == null)
                {
                    _notes.Add(name + ": no ABOUT · " + SheetCredits.RowLabel + " row");
                    yield break;
                }

                row.onClick.Invoke();
                yield return Wait(1.8f);
                var credits = "q9_" + lay + "_credits";
                var sheet = Find(host, "PhoneMenu_" + SheetCredits.Title);
                _notes.Add(credits + ": " + (sheet != null && sheet.gameObject.activeInHierarchy ? Q9Probe(sheet) : "NO PhoneMenu_" + SheetCredits.Title));
                yield return ShotEof(credits);
                Rects(credits, host);
            }
            else if (id == MenuId.ArDuelCreate)
            {
                Button first = null;
                foreach (var b in host.GetComponentsInChildren<Button>(false))
                    if (b != null && b.name == "Row" && b.interactable)
                    {
                        first = b;
                        break;
                    }

                if (first == null)
                {
                    _notes.Add(name + ": no duelist row to pick");
                    yield break;
                }

                first.onClick.Invoke();   // the pick -> the surface-scan create (OpponentCatalog.Pending: cleared by Q9Close)
                yield return Wait(2.4f);
                var pvai = "q9_" + lay + "_pvai_create";
                var create = Find(host, "PlayerVsAiCreate");
                _notes.Add(pvai + ": " + (create != null ? Q9Probe(create)
                    : "NO scan create" + (FindText(host, "LOCKED") ? " (the pick showed its LOCKED line: CanStartConstructedPvAi is false)" : "")));
                yield return ShotEof(pvai);
                Rects(pvai, host);
            }
        }

        /// <summary>Q9a: the Tear prompt over the universe menu (as the q5a step opens it).</summary>
        IEnumerator Q9Tear(string lay)
        {
            Rebuild();
            yield return Wait(2.4f);
            var prompt = WRLDZ.UI.ZoneModePrompt.Open(null, "q9_tear", "Test Tear", null, null, WRLDZ.Core.MapZoneKind.Tear);
            yield return Wait(1.4f);
            var name = "q9_" + lay + "_tearprompt";
            _notes.Add(name + ": " + (prompt != null
                ? "lens gate " + FindText(prompt.transform, "AR LENSES") + "; " + Q9Probe(prompt.transform) : "NO prompt"));
            yield return ShotEof(name);
            if (prompt != null) Rects(name, prompt.transform);
        }

        /// <summary>Q9a: CHOOSE YOUR DUEL through the DUEL piece (as the q1 step), settled.</summary>
        IEnumerator Q9DuelChoice(string lay)
        {
            var menu = Rebuild();
            yield return Wait(2.4f);
            var name = "q9_" + lay + "_duelchoice";
            var duel = Find(menu.MenuCanvas, "Dest_STORY");   // Q6a: DUEL (the centre door is WORLD MAP)
            if (duel != null) Click(duel.gameObject);
            else
            {
                // no DUEL piece found: the menu's own handler, as the piece calls it
                var choice = typeof(DuelDiskMenuUI).GetMethod("OpenDuelChoice", Q9Any, null, Type.EmptyTypes, null);
                _notes.Add(name + ": no Dest_STORY (DUEL)" + (choice != null ? "; opened through OpenDuelChoice" : "; no OpenDuelChoice either"));
                if (choice == null) yield break;
                choice.Invoke(menu, null);
            }

            yield return Wait(3.2f);
            var pop = Find(menu.MenuCanvas, "Popover_DuelChoice");
            _notes.Add(name + ": " + (pop != null ? Q9Probe(pop) : "NO Popover_DuelChoice"));
            yield return ShotEof(name);
            Rects(name, menu);
        }

        /// <summary>Q9a: QUIT's STAY / FOLD sheet (as the q5a step opens it); FOLD (the sign-out) is never pressed.</summary>
        IEnumerator Q9Fold(string lay)
        {
            var menu = Rebuild();
            yield return Wait(2.4f);
            var name = "q9_" + lay + "_fold";
            var quit = typeof(DuelDiskMenuUI).GetMethod("OpenQuitConfirm", Q9Any, null, Type.EmptyTypes, null);
            if (quit == null)
            {
                _notes.Add(name + ": no DuelDiskMenuUI.OpenQuitConfirm()");
                yield break;
            }

            quit.Invoke(menu, null);
            yield return Wait(2.2f);
            var pop = Find(menu.MenuCanvas, "Popover_QuitConfirm");
            var door = menu.MenuCanvas.GetComponentInChildren<WRLDZ.UI.MenuV6.FalseDoorFrame>(true);
            _notes.Add(name + ": " + (door != null ? "cosmos dress " + door.Cosmos : "no door") + "; " +
                       (pop != null ? Q9Probe(pop) : "NO Popover_QuitConfirm"));
            yield return ShotEof(name);
            Rects(name, menu);
        }

        /// <summary>Q9a: the universe menu, then its status line with two lines the menu itself shows (ShowInventory's and
        /// OpenAvatarMenus' own words: a short one and a long one).</summary>
        IEnumerator Q9Menu(string lay)
        {
            var menu = Rebuild();
            yield return Wait(2.6f);
            yield return Q9Compiled();
            var name = "q9_" + lay + "_menu";
            _notes.Add(name + ": " + Q9Status(menu));
            yield return ShotEof(name);
            Rects(name, menu);
            var toast = typeof(DuelDiskMenuUI).GetMethod("Toast", Q9Any, null, new[] { typeof(string) }, null);
            if (toast == null)
            {
                _notes.Add(name + ": no DuelDiskMenuUI.Toast(string): no status shots");
                yield break;
            }

            foreach (var (msg, tag) in new[] { ("No account.", "status"), ("Avatar saved. Re-open hub to refresh header portrait.", "status_long") })
            {
                toast.Invoke(menu, new object[] { msg });
                yield return Wait(.6f);   // inside a hub toast's 2.2 s
                _notes.Add(name + "_" + tag + ": " + Q9Status(menu));
                yield return ShotEof(name + "_" + tag);
                Rects(name + "_" + tag, menu);
            }
        }

        /// <summary>Q9a: run one step; an exception is noted (never thrown on), and the step ends there.</summary>
        IEnumerator Q9Step(string label, IEnumerator e)
        {
            while (true)
            {
                object cur = null;
                var more = false;
                try
                {
                    more = e.MoveNext();
                    if (more) cur = e.Current;
                }
                catch (Exception ex)
                {
                    var why = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                    _notes.Add(label + ": FAILED (" + why.GetType().Name + ": " + why.Message + "); closed, next step");
                    Debug.LogWarning("[WRLDZ MenuV6Capture] " + label + ": " + why);
                }

                if (!more) yield break;
                yield return cur;
            }
        }

        /// <summary>Q9a: whatever a step left open: the hub's sheets, the menu's popovers, the Tear prompt, a pending pick.</summary>
        void Q9Close()
        {
            try
            {
                WRLDZ.Core.OpponentCatalog.ClearPending();
                for (var guard = 0; guard < 4; guard++)
                {
                    var left = GameObject.Find("ZoneModePromptCanvas");
                    if (left == null) break;
                    DestroyImmediate(left);
                }

                Close(FindAnyObjectByType<DuelDiskMenuUI>());
            }
            catch (Exception ex)
            {
                _notes.Add("q9 close: " + ex.Message);
            }
        }

        static IEnumerator Q9Compiled()
        {
            var t0 = Time.realtimeSinceStartup;
            while (ShaderUtil.anythingCompiling && Time.realtimeSinceStartup - t0 < 30f) yield return null;
        }

        /// <summary>Q9a: the first artifact face in the ARTIFACTS grid (ArtScroll / Viewport / Content).</summary>
        static Button Q9FirstArtifact(Transform host)
        {
            var scroll = Find(host, "ArtScroll");
            var content = scroll != null ? Find(scroll, "Content") : null;
            if (content == null) return null;
            for (var i = 0; i < content.childCount; i++)
                if (content.GetChild(i).TryGetComponent(out Button b) && b.isActiveAndEnabled && b.interactable)
                    return b;
            return null;
        }

        /// <summary>Q9a: the live row (its nearest Button) whose words are <paramref name="label"/>.</summary>
        static Button Q9Row(Transform host, string label)
        {
            foreach (var t in host.GetComponentsInChildren<Text>(false))
            {
                if (t == null || t.text == null || !string.Equals(t.text.Trim(), label, StringComparison.OrdinalIgnoreCase)) continue;
                var b = t.GetComponentInParent<Button>();
                if (b != null && b.interactable) return b;
            }

            return null;
        }

        /// <summary>Q9a: what a sheet is drawn with: its frames (the cosmos slate or not), cosmos plates, painter tags and fonts,
        /// so the residue left to convert reads straight from session.json.</summary>
        static string Q9Probe(Transform root)
        {
            if (root == null) return "nothing";
            var frames = new List<string>();
            foreach (var rt in root.GetComponentsInChildren<RectTransform>(false))
                if (rt != null && rt.name.StartsWith("PhoneMenu_", StringComparison.Ordinal))
                    frames.Add(rt.name + (rt.Find("CosmosSlate") != null ? " [cosmos slate]"
                        : rt.GetComponentInChildren<WRLDZ.UI.MenuV6.FalseDoorFrame>(true) != null ? " [false door]" : " [other]"));
            var plates = root.GetComponentsInChildren<WRLDZ.UI.MenuV6.CosmosPlate>(false).Length;
            var painted = new Dictionary<string, int>();
            foreach (var sp in root.GetComponentsInChildren<WRLDZ.UI.MenuV6.SanctuaryPainted>(false))
                if (sp != null) Q9Count(painted, string.IsNullOrEmpty(sp.Painter) ? "?" : sp.Painter);
            var fonts = new Dictionary<string, int>();
            foreach (var t in root.GetComponentsInChildren<Text>(false))
                if (t != null && t.enabled && !string.IsNullOrEmpty(t.text))
                    Q9Count(fonts, t.font != null ? t.font.name : "none");
            return "frames " + (frames.Count == 0 ? "none" : string.Join(", ", frames)) + "; cosmos plates " + plates +
                   "; painted " + Q9Hist(painted) + "; fonts " + Q9Hist(fonts);
        }

        /// <summary>Q9a: the menu's status line (words, font, size, colour) and a hub toast if one is up.</summary>
        static string Q9Status(DuelDiskMenuUI menu)
        {
            var st = menu != null ? Find(menu.MenuCanvas, "Status") : null;
            var t = st != null ? st.GetComponent<Text>() : null;
            var s = t == null ? "no Status line"
                : "Status \"" + t.text + "\" " + (t.font != null ? t.font.name : "no font") + " " + t.fontSize + " #" +
                  ColorUtility.ToHtmlStringRGBA(t.color) + (t.gameObject.activeInHierarchy ? "" : " (hidden)");
            var shell = menu != null ? menu.HubShell : null;
            if (shell != null && shell.ToastHost != null && shell.ToastHost.gameObject.activeInHierarchy)
            {
                var tt = shell.ToastHost.GetComponentInChildren<Text>(false);
                s += "; hub toast \"" + (tt != null ? tt.text : "") + "\"";
            }

            return s;
        }

        static void Q9Count(Dictionary<string, int> d, string k) => d[k] = d.TryGetValue(k, out var n) ? n + 1 : 1;

        static string Q9Hist(Dictionary<string, int> d)
        {
            if (d.Count == 0) return "none";
            var l = new List<KeyValuePair<string, int>>(d);
            l.Sort((a, b) => a.Value != b.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key, b.Key));
            var sb = new StringBuilder();
            foreach (var kv in l) sb.Append(sb.Length > 0 ? " " : "").Append(kv.Key).Append('×').Append(kv.Value);
            return sb.ToString();
        }

        // ------------------------------------------------------------------ Q9c: the pre-duel and duel UI

        /// <summary>Q9c (owner 2026-11-10: "Be sure to include preduel and duel UI."): on the universe, a lab duel started as
        /// DesktopLabApp.LaunchQuickDuel starts its AR Sim duel (PreferDigital, the cinematic on): DUEL SETUP step by step through
        /// its own buttons, START DUEL, the VS sting and the pre-duel beats as they come (first turn, the deploy cut-in, the
        /// shuffle, DRAW HAND, the draw); in the player's Main Phase the HUD at rest, a hand card's inspect / action popup, the
        /// leave confirm (closed with KEEP DUELING; FORFEIT is never pressed), the GY browser; then the opponent's LP to 0 and the
        /// result 1 s / 3 s after it shows (q9d_&lt;lay&gt;_&lt;screen&gt;.png + rects). Landscape, then portrait in a second duel,
        /// then, time allowing, an instant duel without PreferDigital for the AR companion HUD (SYS / MAP). Each pass is skipped
        /// when the session's watchdog would not leave room for it; a failure is a note and the next pass starts.</summary>
        IEnumerator Q9DuelShots()
        {
            var t0 = Time.realtimeSinceStartup;
            var shots0 = _shots.Count;
            using (UniverseOn.Begin())
            {
                foreach (var (w, h, lay, digital, cinematic, minLeft, maxBlock) in new[]
                         {
                             // a cinematic pass takes ~1.5 min, ~4.5 min at worst (every wait to its timeout); an instant one less
                             (1920, 1080, "land", true, true, 300f, 9999f),
                             (1080, 2340, "port", true, true, 300f, 200f),
                             (1920, 1080, "land_ar", false, false, 200f, 260f)
                         })
                {
                    var block = Time.realtimeSinceStartup - t0;
                    var left = MenuV6Capture.SessionLeft(_phase);
                    if (block > maxBlock || left < minLeft)
                    {
                        _notes.Add("q9d " + lay + ": skipped (block " + block.ToString("0", CultureInfo.InvariantCulture) + " s, " +
                                   left.ToString("0", CultureInfo.InvariantCulture) + " s left before the watchdog)");
                        continue;
                    }

                    yield return Q9Step("q9d " + lay, Q9DuelPass(lay, w, h, digital, cinematic));
                }
            }

            _notes.Add("q9d: " + (_shots.Count - shots0) + " shots in " +
                       (Time.realtimeSinceStartup - t0).ToString("0", CultureInfo.InvariantCulture) + " s");
        }

        /// <summary>Q9c: one duel in one layout. <paramref name="cinematic"/> false = the lab's Instant Duel (no setup, no beats).</summary>
        IEnumerator Q9DuelPass(string lay, int w, int h, bool digital, bool cinematic)
        {
            var I = CultureInfo.InvariantCulture;
            var pre = "q9d_" + lay + "_";
            yield return SetSize(w, h);
            var session = WRLDZ.Core.AppSession.Ensure();
            session.RefreshFromStore();
            if (!session.IsLoggedIn)
            {
                // this tool creates no account and switches none (LaunchQuickDuel's EnsureLabTestAccount would)
                _notes.Add(pre + "skipped: not logged in");
                yield break;
            }

            // DesktopLabApp.LaunchQuickDuel's match, as is (the companion pass only drops PreferDigital)
            var c = WRLDZ.Core.ArDuelMatchConfig.Practice();
            c.Launch = WRLDZ.Core.ArDuelLaunchKind.LabTest;
            c.Opponent = WRLDZ.Core.ArDuelOpponentKind.AiLocal;
            c.PreferDigital = digital;
            c.SkipPreDuelCinematic = !cinematic;
            c.SeparationMeters = WRLDZ.Core.ArDuelMatchConfig.DefaultStandM;
            c.FormatTitle = cinematic ? "Desktop Lab · AR Sim Duel" : "Desktop Lab · Instant Duel";
            c.EntrySource = WRLDZ.Core.AppSession.SceneBoot;
            c.ClampSeparation();
            WRLDZ.Presentation.ArPresentationTarget.SetOverride(null);   // EditorSim
            var handle = SceneManager.GetActiveScene().handle;
            var tw = Time.realtimeSinceStartup;
            session.StartArDuel(c);
            while ((SceneManager.GetActiveScene().name != WRLDZ.Core.AppSession.SceneDuel || SceneManager.GetActiveScene().handle == handle) &&
                   Time.realtimeSinceStartup - tw < 25f)
                yield return null;
            if (SceneManager.GetActiveScene().name != WRLDZ.Core.AppSession.SceneDuel || SceneManager.GetActiveScene().handle == handle)
            {
                _notes.Add(pre + "no new DuelSlice within 25 s (scene " + SceneManager.GetActiveScene().name + ")");
                yield break;
            }

            _notes.Add(pre + "DuelSlice " + (Time.realtimeSinceStartup - tw).ToString("0.0", I) + " s after StartArDuel (" +
                       (digital ? "digital" : "AR companion") + (cinematic ? ", cinematic" : ", instant") + ")");

            if (cinematic)
            {
                _q9dSetupOk = false;
                yield return Q9Step(pre + "setup", Q9dSetup(pre));
                if (!_q9dSetupOk) yield break;
            }

            // DuelBootstrap binds the duel's UI once the setup has closed
            DuelUI ui = null;
            tw = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - tw < 30f && (ui = FindAnyObjectByType<DuelUI>()) == null) yield return null;
            if (ui == null)
            {
                var again = GameObject.Find(PreDuelSetupScreen.CanvasName);
                _notes.Add(pre + "no DuelUI within 30 s" + (again != null ? " (DUEL SETUP is open: \"" + Q9dLine(again.transform, "SetupStatus") + "\")" : ""));
                yield break;
            }

            // the VS sting (Bind: a 0.22 s pop-in, a 0.9 s hold)
            GameObject sting = null;
            tw = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - tw < 3f && ui != null)
            {
                sting = Q9dGet<GameObject>(ui, "_vsSting");
                if (sting != null && sting.activeInHierarchy) break;
                yield return null;
            }

            if (sting != null && sting.activeInHierarchy)
            {
                yield return Wait(.3f);
                _notes.Add(pre + "vs: " + (sting != null ? Q9Probe(sting.transform) : "gone"));
                yield return ShotEof(pre + "vs");
            }
            else _notes.Add(pre + "vs: no VS sting seen");

            if (cinematic && ui != null) yield return Q9Step(pre + "beats", Q9dBeats(ui, pre));

            // the player's own Main Phase ("player=True main=True", as the Play-mode test recipe polls it)
            var ef = typeof(DuelUI).GetField("_engine", Q9Any);
            var pf = typeof(DuelUI).GetField("_preDuelComplete", Q9Any);
            WRLDZ.Duel.DuelEngine eng = null;
            var main = false;
            tw = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - tw < 90f && ui != null)
            {
                eng = ef != null ? ef.GetValue(ui) as WRLDZ.Duel.DuelEngine : null;
                if (eng != null && eng.GameOver) break;
                var done = pf == null || pf.GetValue(ui) is bool b && b;
                if (eng != null && done && !eng.OpeningSequenceActive && eng.TurnPlayer == eng.Player && eng.InMainPhase && !eng.IsAwaitingResponse)
                {
                    main = true;
                    break;
                }

                yield return null;
            }

            if (ui == null || eng == null || eng.Player == null || eng.Opponent == null)
            {
                _notes.Add(pre + "no duel to shoot (" + (ui == null ? "DuelUI gone" : "no engine") + ")");
                yield break;
            }

            _notes.Add(pre + "player=" + (eng.TurnPlayer == eng.Player) + " main=" + eng.InMainPhase + " after " +
                       (Time.realtimeSinceStartup - tw).ToString("0.0", I) + " s (turn " + eng.TurnNumber + ", phase " + eng.Phase +
                       (main ? ")" : "; the Main Phase was NOT reached)"));

            // the HUD at rest
            yield return Wait(1.6f);
            yield return Q9Compiled();
            if (ui == null)
            {
                _notes.Add(pre + "the DuelUI went away before the HUD shot (scene " + SceneManager.GetActiveScene().name + ")");
                yield break;
            }

            var canvas = GameObject.Find("DuelCanvas");
            var root = canvas != null ? canvas.transform : ui.transform;
            var companion = Find(root, "ArCompanionPhone");
            var floatHud = Q9dGet<DuelFloatingHud>(ui, "_floatHud");
            _notes.Add(pre + "hud: cosmos " + CosmosPaint.On(root) + " (universe " + CosmosPaint.UniverseOn + "), companion " + (companion != null) +
                       ", floating HUD " + (floatHud != null) + ", Map chip " + (Q9dGet<Button>(ui, "_btnMenu") != null) + "; " + Q9Probe(root));
            yield return ShotEof(pre + "hud");
            Rects(pre + "hud", root);

            // the AR companion's SYS sheet (SYS toggles it)
            if (companion != null)
            {
                var sys = Q9dButton(companion, "SYS", "SYS");
                if (sys != null)
                {
                    sys.onClick.Invoke();
                    yield return Wait(1.2f);
                    _notes.Add(pre + "sys: " + (companion != null ? Q9Probe(companion) : "gone"));
                    yield return ShotEof(pre + "sys");
                    if (companion != null) Rects(pre + "sys", companion);
                    if (sys != null) sys.onClick.Invoke();
                    yield return Wait(.5f);
                }
                else _notes.Add(pre + "sys: no SYS fab");
            }

            // a hand card tapped as the AR hand taps it: _selectedHand + the inspect / action popup
            if (ui != null && !eng.GameOver && eng.Player.Hand.Count > 0)
            {
                WRLDZ.Duel.CardInstance card = null;
                foreach (var ci in eng.Player.Hand)
                    if (ci != null && ci.Def != null && ci.Def.IsMonster)
                    {
                        card = ci;
                        break;
                    }

                if (card == null) card = eng.Player.Hand[0];
                var tap = Q9dMethod(typeof(DuelUI), "OnArHandCardTapped", typeof(WRLDZ.Duel.CardInstance));
                if (tap != null) tap.Invoke(ui, new object[] { card });
                yield return Wait(.9f);
                var insp = Q9dGet<WRLDZ.Presentation.CardInspectPopup>(ui, "_inspect");
                if (ui != null && (insp == null || !insp.IsOpen))
                {
                    // the AR hand was busy (or no tap handler): DuelUI's own card menu
                    var menu = Q9dMethod(typeof(DuelUI), "OpenCardMenu", typeof(WRLDZ.Duel.CardInstance));
                    if (menu != null) menu.Invoke(ui, new object[] { card });
                    yield return Wait(.9f);
                }

                var open = insp != null && insp.IsOpen;
                _notes.Add(pre + "inspect (" + card.Name + ", selected " + (Q9dGet<WRLDZ.Duel.CardInstance>(ui, "_selectedHand") == card) + "): " +
                           (open ? Q9Probe(insp.transform) : "NO inspect popup"));
                yield return ShotEof(pre + "inspect");
                Rects(pre + "inspect", root);
                if (ui != null)
                {
                    Q9dMethod(typeof(DuelUI), "DismissInspectQuiet")?.Invoke(ui, null);
                    Q9dMethod(typeof(DuelUI), "ClearCardSelection")?.Invoke(ui, null);
                }

                yield return Wait(.6f);
            }

            // the leave confirm through its own button (digital: the Map chip; companion: MAP), closed with KEEP DUELING. Only
            // while the duel is unfinished: on a finished duel the same button leaves at once
            if (ui != null && !eng.GameOver)
            {
                var leave = Q9dGet<Button>(ui, "_btnMenu");
                if (leave == null && companion != null) leave = Q9dButton(companion, "MAP", "MAP");
                if (leave != null) leave.onClick.Invoke();
                else Q9dMethod(typeof(DuelUI), "RequestLeaveDuel")?.Invoke(ui, null);
                yield return Wait(.9f);
                var lc = ui != null ? Q9dGet<GameObject>(ui, "_leaveConfirm") : null;
                var up = lc != null && lc.activeInHierarchy;
                _notes.Add(pre + "leave (" + (leave != null ? leave.name : "RequestLeaveDuel") + "): " +
                           (up ? Q9Probe(lc.transform) : "NO leave confirm (scene " + SceneManager.GetActiveScene().name + ")"));
                yield return ShotEof(pre + "leave");
                if (up)
                {
                    Rects(pre + "leave", lc.transform);
                    var keep = Q9dButton(lc.transform, null, "KEEP DUELING");
                    if (keep != null) keep.onClick.Invoke();
                    if (lc != null && lc.activeInHierarchy && ui != null) Q9dMethod(typeof(DuelUI), "HideLeaveConfirm")?.Invoke(ui, null);
                    yield return Wait(.5f);
                    _notes.Add(pre + "leave: " + (keep != null ? "KEEP DUELING" : "HideLeaveConfirm") + ", the confirm " +
                               (lc != null && lc.activeInHierarchy ? "is STILL open" : "closed"));
                }
            }

            // the GY browser through the disk's GY tap (DuelUI.OnArGraveyardTapped)
            if (ui != null && !eng.GameOver)
            {
                var gyTap = Q9dMethod(typeof(DuelUI), "OnArGraveyardTapped", typeof(bool)) ?? Q9dMethod(typeof(DuelUI), "OpenGraveyard", typeof(bool));
                if (gyTap != null)
                {
                    gyTap.Invoke(ui, new object[] { true });
                    yield return Wait(1.0f);
                    var gy = ui != null ? Q9dGet<WRLDZ.Presentation.GraveyardBrowser>(ui, "_gyBrowser") : null;
                    var open = gy != null && gy.IsOpen;
                    _notes.Add(pre + "graveyard (" + eng.Player.Graveyard.Count + " cards): " + (open ? Q9Probe(gy.transform) : "NO GY browser"));
                    yield return ShotEof(pre + "graveyard");
                    Rects(pre + "graveyard", root);
                    if (gy != null) gy.Hide();
                    yield return Wait(.4f);
                }
                else _notes.Add(pre + "graveyard: no GY entry point on DuelUI");
            }

            if (ui == null)
            {
                _notes.Add(pre + "the DuelUI went away before the result (scene " + SceneManager.GetActiveScene().name + ")");
                yield break;
            }

            // the result: the opponent's LP to 0 and the engine's own LP check, then DuelUI's game-over flow; Concede only if
            // that did not end it
            if (!eng.GameOver)
            {
                eng.Opponent.LifePoints = 0;
                var check = typeof(WRLDZ.Duel.DuelEngine).GetMethod("CheckLpWin", Q9Any, null,
                    new[] { typeof(WRLDZ.Duel.DuelistState), typeof(WRLDZ.Duel.DuelistState) }, null);
                if (check != null) check.Invoke(eng, new object[] { eng.Player, eng.Opponent });
                if (!eng.GameOver) eng.Concede(eng.Opponent, "capture");
            }

            GameObject over = null;
            tw = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - tw < 8f && ui != null)
            {
                over = Q9dGet<GameObject>(ui, "_overlay");
                if (over != null && over.activeInHierarchy) break;
                yield return null;
            }

            var shown = over != null && over.activeInHierarchy;
            var title = ui != null ? Q9dGet<Text>(ui, "_overlayTitle") : null;
            var sub = ui != null ? Q9dGet<Text>(ui, "_overlaySub") : null;
            var first = sub != null && sub.text != null ? sub.text.Split('\n')[0] : "";
            _notes.Add(pre + "result: game over " + eng.GameOver + " (" + eng.EndReason + ", winner " +
                       (eng.Winner == null ? "none" : eng.Winner == eng.Player ? "player" : "opponent") + "), overlay " +
                       (shown ? "up " + (Time.realtimeSinceStartup - tw).ToString("0.0", I) + " s after" : "NOT up after 8 s") +
                       (title != null ? "; \"" + title.text + "\" / \"" + first + "\"" : "") + (shown ? "; " + Q9Probe(over.transform) : ""));
            var ta = Time.realtimeSinceStartup;
            foreach (var at in new[] { 1f, 3f })
            {
                while (Time.realtimeSinceStartup - ta < at) yield return null;
                yield return ShotEof(pre + "result_" + at.ToString("0", I) + "s");
            }

            if (ui != null) Rects(pre + "result", root);
        }

        bool _q9dSetupOk;

        /// <summary>Q9c: DUEL SETUP (format, deck, first turn, review) as DuelBootstrap opens it, each step shot, advanced with its
        /// own NEXT, then its own START DUEL; <see cref="_q9dSetupOk"/> once the sheet has closed.</summary>
        IEnumerator Q9dSetup(string pre)
        {
            GameObject setup = null;
            var tw = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - tw < 25f && (setup = GameObject.Find(PreDuelSetupScreen.CanvasName)) == null) yield return null;
            if (setup == null)
            {
                _notes.Add(pre + "setup: no " + PreDuelSetupScreen.CanvasName + " within 25 s");
                yield break;
            }

            yield return Wait(1.6f);   // the sheet's entrance
            yield return Q9Compiled();
            var steps = new[] { "format", "deck", "firstturn", "review" };
            for (var i = 0; i < steps.Length && setup != null; i++)
            {
                var name = pre + "setup_" + steps[i];
                _notes.Add(name + ": cosmos " + CosmosPaint.On(setup.transform) + ", status \"" + Q9dLine(setup.transform, "SetupStatus") + "\"; " +
                           Q9Probe(setup.transform));
                yield return ShotEof(name);
                if (setup == null) break;
                Rects(name, setup.transform);
                if (i == steps.Length - 1) break;
                var next = Q9dButton(setup.transform, "SetupNext", "NEXT");
                if (next == null)
                {
                    _notes.Add(name + ": no NEXT");
                    break;
                }

                next.onClick.Invoke();
                yield return Wait(.9f);
            }

            var start = setup != null ? Q9dButton(setup.transform, "SetupConfirm", "START DUEL") : null;
            if (start == null)
            {
                _notes.Add(pre + "setup: no START DUEL");
                yield break;
            }

            if (!start.interactable) _notes.Add(pre + "setup: START DUEL is not interactable (\"" + Q9dLine(setup.transform, "SetupStatus") + "\")");
            start.onClick.Invoke();   // Confirm checks the deck again and refuses an illegal one
            tw = Time.realtimeSinceStartup;
            while (setup != null && Time.realtimeSinceStartup - tw < 5f) yield return null;
            _q9dSetupOk = setup == null;
            if (!_q9dSetupOk)
                _notes.Add(pre + "setup: still open 5 s after START DUEL (\"" + Q9dLine(setup.transform, "SetupStatus") + "\")");
        }

        /// <summary>Q9c: the pre-duel beats as they come, each shot once at a fixed time into its phase (the cut-in 1.2 s after it
        /// appears); DRAW HAND is shot, then pressed through its own button.</summary>
        IEnumerator Q9dBeats(DuelUI ui, string pre)
        {
            var I = CultureInfo.InvariantCulture;
            var beats = new (DuelCin.Phase state, float at, string name)[]
            {
                (DuelCin.Phase.FirstTurn, 2.4f, "firstturn"), (DuelCin.Phase.FirstTurn, 5.0f, "firstturn_result"),
                (DuelCin.Phase.Deploying, 5.4f, "deploy"), (DuelCin.Phase.Shuffling, .8f, "shuffle"),
                (DuelCin.Phase.AwaitDrawGesture, .35f, "drawhand"), (DuelCin.Phase.Drawing, .5f, "draw")
            };
            var shot = new List<string>();
            var line = new StringBuilder();
            DuelCin cin = null;
            var last = (DuelCin.Phase)(-1);
            var t0 = Time.realtimeSinceStartup;
            var tState = t0;
            var cutSeen = -1f;
            while (Time.realtimeSinceStartup - t0 < 75f && ui != null)
            {
                if (cin == null) ui.TryGetComponent(out cin);
                if (cin == null)
                {
                    // DuelUI adds it once the player's disk exists (up to 120 frames); none by then = no opening sequence
                    if (Time.realtimeSinceStartup - t0 > 10f)
                    {
                        line.Append("no PreDuelCinematic after 10 s");
                        break;
                    }

                    yield return null;
                    continue;
                }

                var now = Time.realtimeSinceStartup;
                var st = cin.State;
                if (st != last)
                {
                    line.Append(line.Length > 0 ? ", " : "").Append(st).Append(' ').Append((now - t0).ToString("0.0", I));
                    last = st;
                    tState = now;
                }

                if (st == DuelCin.Phase.Complete) break;
                string want = null;
                if (st == DuelCin.Phase.Deploying && cutSeen < 0f && FindAnyObjectByType<WRLDZ.Presentation.ArInteraction.DeployCutIn>() != null)
                    cutSeen = now;
                if (st == DuelCin.Phase.Deploying && cutSeen >= 0f && now - cutSeen >= 1.2f && !shot.Contains("cutin")) want = "cutin";
                else
                    foreach (var (state, at, name) in beats)
                        if (state == st && now - tState >= at && !shot.Contains(name))
                        {
                            want = name;
                            break;
                        }

                if (want == null)
                {
                    yield return null;
                    continue;
                }

                shot.Add(want);
                yield return ShotEof(pre + want);
                if (want == "cutin")
                {
                    var cut = FindAnyObjectByType<WRLDZ.Presentation.ArInteraction.DeployCutIn>();
                    _notes.Add(pre + "cutin: " + (cut != null ? Q9Probe(cut.transform) : "gone"));
                }

                if (want == "drawhand" && cin != null)
                {
                    var draw = Q9dGet<Button>(cin, "_drawFallbackBtn");
                    var up = draw != null && draw.isActiveAndEnabled;
                    _notes.Add(pre + "drawhand: DRAW HAND " + (up ? "shown; " + Q9Probe(draw.transform.root) : draw != null ? "NOT shown" : "missing"));
                    if (draw != null) draw.onClick.Invoke();
                    else cin.RequestDraw();
                }
            }

            _notes.Add(pre + "beats: " + line + (last == DuelCin.Phase.Complete ? "" : " (NOT complete)") + "; shot " +
                       (shot.Count == 0 ? "none" : string.Join(" ", shot)) + (cutSeen < 0f ? "; no deploy cut-in seen" : ""));
        }

        /// <summary>Q9c: a private field of a duel component (DuelUI / PreDuelCinematic keep their widgets private).</summary>
        static T Q9dGet<T>(object o, string field) where T : class
        {
            var f = o != null ? o.GetType().GetField(field, Q9Any) : null;
            return f != null ? f.GetValue(o) as T : null;
        }

        static MethodInfo Q9dMethod(Type t, string name, params Type[] args) => t.GetMethod(name, Q9Any, null, args, null);

        /// <summary>Q9c: the live button named <paramref name="name"/>, else the one whose words are <paramref name="label"/>.</summary>
        static Button Q9dButton(Transform root, string name, string label)
        {
            if (root == null) return null;
            var all = root.GetComponentsInChildren<Button>(false);
            if (!string.IsNullOrEmpty(name))
                foreach (var b in all)
                    if (b != null && b.name == name)
                        return b;
            if (!string.IsNullOrEmpty(label))
                foreach (var b in all)
                {
                    if (b == null) continue;
                    foreach (var t in b.GetComponentsInChildren<Text>(true))
                        if (t != null && t.text != null && string.Equals(t.text.Trim(), label, StringComparison.OrdinalIgnoreCase))
                            return b;
                }

            return null;
        }

        /// <summary>Q9c: the words of the first Text under <paramref name="child"/> (the setup's status line).</summary>
        static string Q9dLine(Transform root, string child)
        {
            var c = Find(root, child);
            var t = c != null ? c.GetComponentInChildren<Text>(true) : null;
            return t != null && t.text != null ? t.text.Replace("\n", " / ") : "";
        }

        /// <summary>
        /// P2: for 1920×1080 and 1080×2340 — the live title (TitleStage on its own canvas, the clock frozen, the menu torn
        /// down first: its opaque canvas sorts above the title's 49) at raw 21.6 (the live title's first frame = the Genesis
        /// clip's last, frame 648: the video-end check), 22.2 (the Tears start), 22.9 / 24.8 / 24.9 (land; port 21.6 / 24.9:
        /// the approved stills v63_title_16b / 17 / 18, v63_portrait_05; out_p2/probe title_land_page_*.png); the boot handoff as
        /// the page's boot cut composes it (the title left at raw 24.6, frozen at 24.6 + u, gone from u 1.5; the menu in its
        /// #enter mode at u) at u 0 / .6 / 1 / 1.5 / 1.8 / 2.3 / 2.6 / 2.95 (out_p2/handoff/&lt;layout&gt;/ref_u*.png,
        /// v63_handoff_02 / 02b / 02c / 03) and as a 30 fps sequence u 0 → 3.2; the cold open at .3 / .9 / 1.6 / 2.8
        /// (v63_menu_00a / b / c). The menu is rebuilt at rest afterwards.
        /// </summary>
        IEnumerator P2Shots()
        {
            foreach (var (w, h, lay) in new[] { (1920, 1080, "land"), (1080, 2340, "port") })
            {
                yield return SetSize(w, h);
                var kind = w >= h ? MenuLayoutKind.Landscape : MenuLayoutKind.Portrait;
                ClearMenu();   // the menu's canvas (sort 50, opaque) would cover the title canvas (49)
                // P3: the Genesis clip's own end into the live title (the held last frame fading over the live one)
                if (_phase.StartsWith("p3")) yield return GenesisCut(kind, lay);
                RectTransform tc = null;
                TitleStage ts = null;
                try
                {
                    tc = WrldzTheme.Canvas("TitleCaptureCanvas", 49, aspect: true);
                    ts = TitleStage.Build(tc, kind, new TitleStage.Options { Video = false, StartRaw = TitleStage.GenEndRaw });
                }
                catch (Exception ex)
                {
                    _notes.Add(lay + " title: " + ex.Message);
                }

                if (ts != null)
                {
                    foreach (var raw in lay == "land" ? new[] { 21.6, 22.2, 22.9, 24.8, 24.9 } : new[] { 21.6, 24.9 })
                    {
                        ts.Freeze(raw);
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        Shot("title_" + lay + "_raw" + raw.ToString("0.0", CultureInfo.InvariantCulture), 1);
                    }

                    if (ts.Missing.Count > 0) _notes.Add(lay + " title missing: " + string.Join(", ", ts.Missing));
                }

                // the boot handoff (D8): the kept title under the menu's #enter mode
                if (ts != null) ts.Leave(24.6);
                MenuV6Clock.Freeze(0f);   // an entrance built on a clock frozen past its end finishes on its first frame
                var menu = RebuildWith(MenuEntry.Mode.FromTitle);
                yield return Wait(.6f);
                // (P3: + u 1.7 / 1.75 / 1.85 / 1.9 / 1.95, the carve rim's window, where the P2 landing showed an ellipse)
                foreach (var u in new[] { 0, .6f, 1f, 1.5f, 1.7f, 1.75f, 1.8f, 1.85f, 1.9f, 1.95f, 2.3f, 2.6f, 2.95f })
                {
                    MenuV6Clock.Freeze(u);
                    if (ts != null) ts.Freeze(24.6 + u);
                    if (tc != null) tc.gameObject.SetActive(u < 1.5f);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Shot("handoff_" + lay + "_u" + u.ToString("0.00", CultureInfo.InvariantCulture), 1);
                }

                var seq = Path.Combine(_out, "handoff_" + lay + "_30fps");
                Directory.CreateDirectory(seq);
                for (var i = 0; i <= 96; i++)
                {
                    var u = i / 30f;
                    MenuV6Clock.Freeze(u);
                    if (ts != null) ts.Freeze(24.6 + u);
                    if (tc != null) tc.gameObject.SetActive(u < 1.5f);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Frame(Path.Combine(seq, "f" + i.ToString("000") + ".jpg"));
                }

                if (tc != null) Destroy(tc.gameObject);
                // the cold open (D10: the first-time path's world load, a duel's return); the clock was left frozen at the
                // handoff's 3.2 s, past the cold open's 3.0 s end: start it at 0
                MenuV6Clock.Freeze(0f);
                menu = RebuildWith(MenuEntry.Mode.ColdOpen);
                yield return Wait(.6f);
                foreach (var t in new[] { .3f, .9f, 1.6f, 2.8f })
                {
                    MenuV6Clock.Freeze(t);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Shot("cold_" + lay + "_t" + t.ToString("0.0", CultureInfo.InvariantCulture), 1);
                }

                MenuV6Clock.Unfreeze();
                Rebuild();
                yield return Wait(.4f);
            }
        }

        /// <summary>
        /// P3 (the P2 landing's video -> title step, fixed by GenesisVideo.HoldAndFade): the real clip played to its natural end
        /// into the live title, on a live clock. The clip is sought to 20.9 s once it shows a frame (no 21 s wait); frames are
        /// written from raw 21.2 until 0.8 s after the title went live (genesis_&lt;layout&gt;_cut/, timings in t.csv: wall s
        /// since live, raw, live, the held frame's alpha), plus stills just before the cut and 0.2 / 0.45 s after it. Skipped
        /// with a note when the local clip is missing (a clone) or fails.
        /// </summary>
        IEnumerator GenesisCut(MenuLayoutKind kind, string lay)
        {
            if (TitleStage.GenesisClip(kind) == null)
            {
                _notes.Add(lay + " genesis cut: no local clip (MenuV6Local), not shot");
                yield break;
            }

            MenuV6Clock.Unfreeze();
            RectTransform tc = null;
            TitleStage ts = null;
            try
            {
                tc = WrldzTheme.Canvas("TitleCutCanvas", 49, aspect: true);
                ts = TitleStage.Build(tc, kind, new TitleStage.Options { Video = true, StartRaw = TitleStage.GenEndRaw });
            }
            catch (Exception ex)
            {
                _notes.Add(lay + " genesis cut: " + ex.Message);
            }

            if (ts == null || ts.Video == null)
            {
                _notes.Add(lay + " genesis cut: the title built without its clip");
                if (tc != null) Destroy(tc.gameObject);
                yield break;
            }

            // the clip's first frame, then the seek near its end
            var t0 = Time.realtimeSinceStartup;
            while (ts.Video != null && !ts.IsLive && ts.Video.Raw <= 0 && Time.realtimeSinceStartup - t0 < 8f) yield return null;
            var vp = ts.Video != null ? ts.Video.GetComponent<UnityEngine.Video.VideoPlayer>() : null;
            if (vp != null && !ts.IsLive) vp.time = 20.9;
            var seq = Path.Combine(_out, "genesis_" + lay + "_cut");
            Directory.CreateDirectory(seq);
            var csv = new StringBuilder("i,wall_since_live,raw,live,held_alpha\n");
            var liveAt = -1f;
            var pre = false;
            var post2 = false;
            var post45 = false;
            var n = 0;
            t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 26f)
            {
                yield return new WaitForEndOfFrame();
                var now = Time.realtimeSinceStartup;
                if (ts.IsLive && liveAt < 0) liveAt = now;
                if (ts.Raw < 21.2 && !ts.IsLive) continue;
                var held = GameObject.Find("GenesisVideo");
                var heldImg = held != null ? held.GetComponent<RawImage>() : null;
                var since = liveAt < 0 ? -1f : now - liveAt;
                if (!ts.IsLive && ts.Raw >= 21.45 && !pre)
                {
                    pre = true;
                    Shot("genesis_" + lay + "_cut_pre_raw" + ts.Raw.ToString("0.00", CultureInfo.InvariantCulture), 1);
                }
                else if (since >= .2f && !post2)
                {
                    post2 = true;
                    Shot("genesis_" + lay + "_cut_live+0.20", 1);
                }
                else if (since >= .45f && !post45)
                {
                    post45 = true;
                    Shot("genesis_" + lay + "_cut_live+0.45", 1);
                }

                Frame(Path.Combine(seq, "f" + n.ToString("000") + ".jpg"));
                csv.Append(n).Append(',').Append(since.ToString("0.000", CultureInfo.InvariantCulture)).Append(',')
                    .Append(ts.Raw.ToString("0.000", CultureInfo.InvariantCulture)).Append(',').Append(ts.IsLive ? 1 : 0).Append(',')
                    .Append(heldImg != null ? heldImg.color.a.ToString("0.000", CultureInfo.InvariantCulture) : "-").Append('\n');
                n++;
                if (since >= .8f) break;
            }

            File.WriteAllText(Path.Combine(seq, "t.csv"), csv.ToString());
            if (liveAt < 0) _notes.Add(lay + " genesis cut: the title never went live in 26 s (" + n + " frames)");
            if (tc != null) Destroy(tc.gameObject);
            yield return null;
        }

        /// <summary>
        /// P3: for 1920×1080 and 1080×2340 — each Stone sheet held at fixed sheet times (StoneSheet.ShowAt; the Stone's clock
        /// frozen at 2.8): CHOOSE YOUR DUEL u .35 / .8 / 1.3 / 1.9 / 2.6 / 4 (the frame chunks, the cards dealt and turned:
        /// v63_menu_03 / 03b, v63_portrait_00b), the five ledgers at rest u 3 and STORY's opening u .5 / 1 / 1.6 (v63_menu_08,
        /// v63_relics_03, v63_portrait_00c), the Ring seek u .4 / .9 / 1.5 / 2 / 2.35 (never past RingSheet.GoAt: it would leave
        /// the scene; v63_relics_04 / 04b / 04c), QUIT u .6 / 3; each sheet's close at v .4 / .9 / 1.5 (DUEL) or .15 / .45 / .9
        /// (the 1.35x sheets; StoneSheet.ShowCloseAt) and the Stone once it is gone ("_closed": must equal the t2.8 still); DUEL's
        /// open + close as a 30 fps sequence (land, the pop scan); then on a live clock the BAZAAR CTA's overlay in the false door
        /// at rest and SETTINGS at rest and .25 s into its close (the FrameGhost). The menu is rebuilt at rest afterwards.
        /// </summary>
        IEnumerator P3Shots()
        {
            foreach (var (w, h, lay) in new[] { (1920, 1080, "land"), (1080, 2340, "port") })
            {
                yield return SetSize(w, h);
                MenuV6Clock.Freeze(2.8f);
                var menu = Rebuild();
                yield return Wait(.6f);
                if (!menu.IsMenuV6)
                {
                    _notes.Add("p3 " + lay + ": the legacy menu built; no sheet shots");
                    continue;
                }

                // P4 (the P3 landing's compare): the sheet times of the approved stills themselves — v63_menu_03 at u 3.4, the
                // ledgers (story v63_menu_08, deck v63_relics_03) at u 1.2, the Ring 04 / 04b / 04c at u 1.9 / 2.2 / 2.4 (2.4 is
                // RingSheet.GoAt, where the seek holds and leaves the scene: shot a hair before it, the same held frame)
                var plan = new (string control, string id, double[] us)[]
                {
                    ("Dest_STORY", "duel", new[] { .35, .8, 1.3, 1.9, 2.6, 3.4, 4.0 }),
                    ("Dest_DECK", "deck", new[] { 1.2, 3.0 }),
                    ("Dest_BAG", "bag", new[] { 3.0 }),
                    ("Dest_BAZAAR", "bazaar", new[] { 3.0 }),
                    ("Tert_VIEW", "view", new[] { 3.0 }),
                    ("Quit", "quit", new[] { .6, 3.0 })
                };
                foreach (var (control, id, us) in plan)
                {
                    var c = Find(menu.MenuCanvas, control);
                    if (c == null)
                    {
                        _notes.Add("p3 " + lay + " " + id + ": control " + control + " missing");
                        continue;
                    }

                    Click(c.gameObject);
                    yield return null;
                    var sheet = menu.Sheet;
                    if (sheet == null)
                    {
                        _notes.Add("p3 " + lay + " " + id + ": no sheet opened");
                        Close(menu);
                        continue;
                    }

                    foreach (var u in us)
                    {
                        if (id == "ring" && u >= RingSheet.GoAt) continue;
                        sheet.ShowAt(u);
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        Shot("p3_" + lay + "_" + id + "_u" + u.ToString("0.00", CultureInfo.InvariantCulture), 1);
                    }

                    // DUEL (land): the open u 0 -> 2.6 and the close v 0 -> 1.9 as a 30 fps sequence, for the pop scan (§6 P3 verify)
                    if (id == "duel" && lay == "land")
                    {
                        var dseq = Path.Combine(_out, "p3_land_duel_30fps");
                        Directory.CreateDirectory(dseq);
                        var fi = 0;
                        for (var i = 0; i <= 78; i++)
                        {
                            sheet.ShowAt(i / 30.0);
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            Frame(Path.Combine(dseq, "f" + (fi++).ToString("000") + ".jpg"));
                        }

                        for (var i = 1; i <= 57; i++)
                        {
                            sheet.ShowCloseAt(2.6 + i / 30.0, i / 30.0);
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            Frame(Path.Combine(dseq, "f" + (fi++).ToString("000") + ".jpg"));
                        }
                    }

                    // the close at fixed close times (frozen clock), then the Stone once the sheet is gone (it must equal the
                    // t2.8 still: keystone, room DOM, torch and the door all back at rest)
                    var uRest = us[us.Length - 1];
                    if (id == "ring" && uRest >= RingSheet.GoAt) uRest = RingSheet.GoAt - .05;
                    foreach (var v in id == "duel" ? new[] { .4, .9, 1.5 } : new[] { .15, .45, .9 })
                    {
                        sheet.ShowCloseAt(id == "ring" ? uRest : uRest + v, v);   // the Ring closes from its held frame
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        Shot("p3_" + lay + "_" + id + "_close_v" + v.ToString("0.00", CultureInfo.InvariantCulture), 1);
                    }

                    Close(menu);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Shot("p3_" + lay + "_" + id + "_closed", 1);
                }

                // on a live clock: the false door over an overlay (the BAZAAR ledger's CTA), SETTINGS and its close
                MenuV6Clock.Unfreeze();
                var bz = Find(menu.MenuCanvas, "Dest_BAZAAR");
                if (bz != null)
                {
                    Click(bz.gameObject);
                    yield return null;
                    var cta = Find(menu.MenuCanvas, "Cta");
                    if (cta != null)
                    {
                        var b = cta.GetComponent<Button>();
                        if (b != null) b.onClick.Invoke();
                        yield return Wait(2.6f);
                        yield return new WaitForEndOfFrame();
                        Shot("p3_" + lay + "_bazaar_overlay_rest", 1);
                    }
                    else _notes.Add("p3 " + lay + ": the BAZAAR ledger has no Cta");

                    Close(menu);
                    yield return null;
                }

                var set = Find(menu.MenuCanvas, "Tert_SET");
                if (set != null)
                {
                    Click(set.gameObject);
                    yield return Wait(2.6f);
                    yield return new WaitForEndOfFrame();
                    Shot("p3_" + lay + "_settings_rest", 1);
                    Transform close = null;
                    foreach (var shell in FindObjectsByType<MenuShell>())
                        if (shell != null && shell.OverlayOnly && shell.ModalHost != null && close == null)
                            close = Find(shell.ModalHost, "Close");
                    var cb = close != null ? close.GetComponent<Button>() : null;
                    if (cb != null)
                    {
                        cb.onClick.Invoke();
                        yield return Wait(.25f);
                        yield return new WaitForEndOfFrame();
                        Shot("p3_" + lay + "_settings_close_0.25", 1);
                        yield return Wait(2.3f);
                    }
                    else _notes.Add("p3 " + lay + ": SETTINGS has no Close");

                    Close(menu);
                }

                MenuV6Clock.Unfreeze();
                Rebuild();
                yield return Wait(.4f);
            }
        }

        /// <summary>
        /// P4: for 1920×1080 and 1080×2340 — the deck builder (the offering hall) opened through the hub's overlay shell
        /// (MenuShell.ShowOverlay(DeckCollection), the DECK ledger's route), on the owner's real decks, held at hall times: the
        /// collection at 1.5 s (v63_deck_01, the entrance done) and the editor at rest (6.8 s, v63_deck_04's time), the inspect
        /// sheet on the first collection card at rest (v63_deck_03), the +1 flight drawn on its own (HallProbe.FlyPreview:
        /// no TryAdd) at u .2 / .4 / .6 and the landing burst at .9, a search with chips (an EXCLUDE word typed through the
        /// field + the MONSTER chip, in memory; the chip pop at .2 and at rest), the deck select (the Caret's tap opens the
        /// on-hand deck list; no deck is switched), DRAW 5 open, the box shut the way SAVE shuts it (.2 / .32 / 1.77 s:
        /// v63_deck_05, shot without saving; HallProbe.Seal) and the lid lifting again as a deck select lifts it (.1 / .25 / .5).
        /// The hall is closed by ClearOverlays (never through the back chip: no save).
        /// </summary>
        IEnumerator P4Shots()
        {
            foreach (var (w, h, lay) in new[] { (1920, 1080, "land"), (1080, 2340, "port") })
            {
                yield return SetSize(w, h);
                var menu = Rebuild();
                yield return Wait(.6f);
                // P5 (the P4 landing: the hub makes its overlay shell lazily, so none existed to look up): the deck builder is
                // opened the way the player opens it — the DECK recess, then its ledger's CTA (OpenDeckHub); the legacy menu's
                // DECK tile goes there at once
                var dest = Find(menu.MenuCanvas, "Dest_DECK");
                if (dest == null)
                {
                    _notes.Add("p4 " + lay + ": no Dest_DECK control");
                    continue;
                }

                Click(dest.gameObject);
                yield return null;
                var deckCta = Find(menu.MenuCanvas, "Cta");
                var deckCtaBtn = deckCta != null ? deckCta.GetComponent<Button>() : null;
                if (deckCtaBtn != null) deckCtaBtn.onClick.Invoke();
                yield return Wait(.3f);
                var shell = menu.HubShell;
                if (shell == null || shell.ModalHost == null)
                {
                    _notes.Add("p4 " + lay + ": the DECK route opened no hub overlay shell");
                    Close(menu);
                    continue;
                }

                yield return Wait(.3f);   // the ledger sheet closes itself on its CTA (RecessSheet.OnCta), then the route runs
                var hall = shell.ModalHost != null ? shell.ModalHost.GetComponentInChildren<DeckHall>(true) : null;
                var probe = hall != null ? hall.GetComponent<DeckCollectionScreen.HallProbe>() : null;
                if (hall == null || probe == null)
                {
                    _notes.Add("p4 " + lay + ": the deck builder did not build the hall: " + DeckHall.WhyNot());
                    shell.ClearOverlays();
                    continue;
                }

                foreach (var at in new[] { 1.5, 6.8 })
                {
                    hall.FreezeAt(at);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Shot("p4_" + lay + "_deck_t" + at.ToString("0.00", CultureInfo.InvariantCulture), 1);
                }

                MenuV6Clock.Unfreeze();
                if (probe.ShowFirstCard())
                {
                    hall.FreezeAt(hall.Now + 2.0);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Shot("p4_" + lay + "_deck_inspect", 1);
                    MenuV6Clock.Unfreeze();
                    // the +1 flight, drawn only (no TryAdd: the deck is not touched)
                    var tf = hall.Now;
                    if (probe.FlyPreview())
                    {
                        foreach (var du in new[] { .2, .4, .6, .9 })
                        {
                            hall.FreezeAt(tf + du);
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            Shot("p4_" + lay + "_deck_plus1_u" + du.ToString("0.00", CultureInfo.InvariantCulture), 1);
                        }

                        MenuV6Clock.Unfreeze();
                        yield return Wait(1.6f);
                    }
                    else _notes.Add("p4 " + lay + ": no +1 flight (no MAIN slot)");

                    probe.HideCard();
                    yield return Wait(1.6f);
                }
                else _notes.Add("p4 " + lay + ": no collection card to inspect");

                // a search with chips (in memory: the EXCLUDE word through the field, the MONSTER chip)
                var tq = hall.Now;
                var q = probe.SearchPreview();
                if (q != null)
                {
                    foreach (var du in new[] { .2, 1.2 })
                    {
                        hall.FreezeAt(tq + du);
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        Shot("p4_" + lay + "_deck_search_" + du.ToString("0.0", CultureInfo.InvariantCulture), 1);
                    }

                    MenuV6Clock.Unfreeze();
                    probe.ClearSearch();
                    yield return Wait(.6f);
                }
                else _notes.Add("p4 " + lay + ": nothing to search (empty collection)");

                // the deck select: the Caret's own tap opens the on-hand deck list (no deck is picked)
                var caret = Find(hall.transform, "Caret");
                if (caret != null)
                {
                    var ped = new PointerEventData(EventSystem.current);
                    ExecuteEvents.Execute(caret.gameObject, ped, ExecuteEvents.pointerDownHandler);
                    ExecuteEvents.Execute(caret.gameObject, ped, ExecuteEvents.pointerUpHandler);
                    yield return Wait(.5f);
                    hall.FreezeAt(hall.Now);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Shot("p4_" + lay + "_deck_select", 1);
                    MenuV6Clock.Unfreeze();
                    if (Find(hall.transform, "DeckDropdown") == null) _notes.Add("p4 " + lay + ": the Caret opened no DeckDropdown");
                    ped = new PointerEventData(EventSystem.current);
                    ExecuteEvents.Execute(caret.gameObject, ped, ExecuteEvents.pointerDownHandler);
                    ExecuteEvents.Execute(caret.gameObject, ped, ExecuteEvents.pointerUpHandler);
                    yield return Wait(.4f);
                }
                else _notes.Add("p4 " + lay + ": no Caret");

                if (probe.DrawFive(true))
                {
                    hall.FreezeAt(hall.Now + 2.0);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Shot("p4_" + lay + "_deck_draw5", 1);
                    MenuV6Clock.Unfreeze();
                    probe.DrawFive(false);
                }
                else _notes.Add("p4 " + lay + ": MAIN is empty (no DRAW 5 shot)");

                probe.Seal();
                var t0 = hall.Now;
                foreach (var dt in new[] { .2, .32, 1.77 })
                {
                    hall.FreezeAt(t0 + dt);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Shot("p4_" + lay + "_deck_sealed_" + dt.ToString("0.00", CultureInfo.InvariantCulture), 1);
                }

                MenuV6Clock.Unfreeze();
                // the lid lifts again, as a deck select (or the next edit) lifts it
                probe.Unseal();
                var tl = hall.Now;
                foreach (var dv in new[] { .1, .25, .5 })
                {
                    hall.FreezeAt(tl + dv);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Shot("p4_" + lay + "_deck_lid_" + dv.ToString("0.00", CultureInfo.InvariantCulture), 1);
                }

                MenuV6Clock.Unfreeze();
                Rects("p4_" + lay + "_deck", hall.transform);
                shell.ClearOverlays();
                yield return null;
            }

            Rebuild();
            yield return Wait(.4f);
        }

        /// <summary>
        /// P5: for 1920×1080 and 1080×2340 — the idle ladder at the page's reference times (out_p5/raw/&lt;layout&gt;/idle/refs:
        /// the first omen 18.468 + .2 / .45 / .8 / 1.3 / 2 / 2.6, the whisper 34.1-36.1), the story beat (#dread, d0 2.8) at the
        /// approved cut's frame times (menu_dread_demo / menu_dread_portrait; the dread stills 6.3 / 8.6 / 12.2 / 13.6 / 15.2 /
        /// 17.8, portrait 4.8 / 13.6), the Profiler's render counters at rest / in the omen / at the sky-lid (budget_p5.json,
        /// with MenuV6Budget's quad counts), the portrait safe area under a simulated 110 / 60 px inset, the back key
        /// (<see cref="BackShots"/>), Battery Saver (the test override: the player's setting is never touched), a 17 s idle at
        /// 30 fps (t 4-21: the live smoke and the first omen, for hrpop.py) and the title's fog at raw 24.9 / 25. The menu is
        /// rebuilt at rest afterwards.
        /// </summary>
        IEnumerator P5Shots()
        {
            var I = CultureInfo.InvariantCulture;
            var idleT = new[] { 2.8, 18.468, 18.668, 18.918, 19.268, 19.768, 20.468, 21.068, 34.1, 34.5, 35.0, 35.6, 36.1 };
            var storyT = new[]
            {
                2.8, 3.8, 4.8, 5.3, 5.8, 6.3, 6.8, 7.3, 7.8, 8.3, 8.6, 8.8, 9.3, 9.8, 10.3, 10.8, 11.3, 11.8, 12.2, 12.3, 12.8, 13.3, 13.6,
                13.8, 14.3, 14.8, 15.2, 15.8, 16.8, 17.8, 18.8, 19.766667
            };
            var budget = new StringBuilder("{");
            var firstLay = true;
            foreach (var (w, h, lay) in new[] { (1920, 1080, "land"), (1080, 2340, "port") })
            {
                yield return SetSize(w, h);
                var menu = Rebuild();
                yield return Wait(.8f);
                var stone = menu.Stone;
                if (stone == null)
                {
                    _notes.Add("p5 " + lay + ": the legacy menu built; no P5 shots");
                    continue;
                }

                if (stone.Dread == null) _notes.Add("p5 " + lay + ": no dread ladder (dread data missing)");
                if (stone.Smoke == null)
                    _notes.Add("p5 " + lay + ": no live smoke (" + (CelSmokeShader.Get() == null ? "the shader is missing or does not compile" : "smoke data missing") + ")");

                foreach (var t in idleT)
                {
                    MenuV6Clock.Freeze((float)t);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Shot("p5_" + lay + "_idle_t" + t.ToString("0.000", I), 1);
                }

                if (stone.Dread != null)
                {
                    stone.Dread.PlayStory(0);
                    foreach (var t in storyT)
                    {
                        MenuV6Clock.Freeze((float)t);
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        Shot("p5_" + lay + "_story_t" + t.ToString("0.000", I), 1);
                    }

                    stone.Dread.StopStory();
                }

                budget.Append(firstLay ? "" : ",").Append("\n  ").Append(Q(lay)).Append(": {");
                firstLay = false;
                yield return Profile(stone, "rest", 2.8, false, budget, true);
                yield return Profile(stone, "omen", 19.268, false, budget, false);
                yield return Profile(stone, "story_skylid", 13.6, true, budget, false);
                budget.Append('}');

                if (lay == "port" && stone.Safe != null)
                {
                    var cs = new Vector3[4];
                    stone.Stage.GetWorldCorners(cs);
                    var k = (cs[2].x - cs[0].x) / 1080f;
                    SafeArea.Override = Rect.MinMaxRect(cs[0].x, cs[0].y + 60f * k, cs[2].x, cs[2].y - 110f * k);
                    stone.Safe.Apply(true);
                    MenuV6Clock.Freeze(2.8f);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Shot("p5_port_safe_top110_bottom60_t2.8", 1);
                    SafeArea.Override = null;
                    stone.Safe.Apply(true);
                }

                yield return BackShots(menu, lay);

                WrldzTheme.BatterySaverOverride = true;
                menu = Rebuild();
                yield return Wait(.6f);
                foreach (var t in new[] { 2.8, 19.268 })
                {
                    MenuV6Clock.Freeze((float)t);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Shot("p5_" + lay + "_saver_t" + t.ToString("0.000", I), 1);
                }

                WrldzTheme.BatterySaverOverride = null;
                MenuV6Clock.Unfreeze();

                menu = Rebuild();
                yield return Wait(.6f);
                var seq = Path.Combine(_out, "p5_" + lay + "_idle_4-21s_30fps");
                Directory.CreateDirectory(seq);
                for (var i = 0; i <= 17 * 30; i++)
                {
                    MenuV6Clock.Freeze(4f + i / 30f);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Frame(Path.Combine(seq, "f" + i.ToString("000") + ".jpg"));
                }

                MenuV6Clock.Unfreeze();
                yield return TitleFogShots(w >= h ? MenuLayoutKind.Landscape : MenuLayoutKind.Portrait, lay);
                Rebuild();
                yield return Wait(.4f);
            }

            budget.Append("\n}\n");
            try { File.WriteAllText(Path.Combine(_out, "budget_p5.json"), budget.ToString()); }
            catch (Exception ex) { _notes.Add("budget_p5.json: " + ex.Message); }
        }

        /// <summary>P5 (BUILD_PLAN §6 P5 step 3; the P5 review): the back key on a live clock. <see cref="MenuBack.Press"/> is
        /// what WrldzInput.KeyDown(Escape) runs (the Editor cannot press a phone's back button): CHOOSE YOUR DUEL at rest, back
        /// (the popover's STAY: the sheet's own close) and the Stone after it; SETTINGS in the hub's overlay shell at rest,
        /// back (the top sheet's Close) and the Stone after it; then back on the bare menu (nothing). Each press's result goes
        /// to the notes. The deck builder is never backed out of here (its Close runs RequestLeaveEditor, which saves a
        /// complete deck).</summary>
        IEnumerator BackShots(DuelDiskMenuUI menu, string lay)
        {
            var back = menu != null ? menu.Back : null;
            if (back == null)
            {
                _notes.Add("p5 " + lay + " back: no MenuBack on the main menu");
                yield break;
            }

            MenuV6Clock.Unfreeze();
            // Q6a: DUEL sits on the story recess
            foreach (var (control, id, open, after) in new[] { ("Dest_STORY", "duel", 4.5f, 2.2f), ("Tert_SET", "settings", 2.6f, 2.6f) })
            {
                var c = Find(menu.MenuCanvas, control);
                if (c == null)
                {
                    _notes.Add("p5 " + lay + " back " + id + ": control " + control + " missing");
                    continue;
                }

                Click(c.gameObject);
                yield return Wait(open);
                yield return new WaitForEndOfFrame();
                Shot("p5_" + lay + "_back_" + id + "_open", 1);
                var ok = back.Press();
                _notes.Add("p5 " + lay + " back on " + id + ": " + back.Last + (ok ? "" : " (not handled)"));
                yield return Wait(after);
                yield return new WaitForEndOfFrame();
                Shot("p5_" + lay + "_back_" + id + "_after", 1);
                Close(menu);
                yield return null;
            }

            var bare = back.Press();
            _notes.Add("p5 " + lay + " back on the bare menu: " + back.Last + (bare ? " (it did something)" : ""));
        }

        /// <summary>P5: the Profiler's render counters (last frame of 12, the clock frozen at <paramref name="t"/>) and
        /// MenuV6Budget's own counts, as one JSON member. P6: the counters this Editor publishes (found by name), the Game
        /// view's statistics and, with <paramref name="audit"/>, the per-canvas draw-order audit (<see cref="BatchAudit"/>).</summary>
        IEnumerator Profile(MenuV6Stage stone, string label, double t, bool story, StringBuilder sb, bool first, bool audit = false)
        {
            if (story && stone.Dread != null) stone.Dread.PlayStory(0);
            MenuV6Clock.Freeze((float)t);
            yield return null;
            var recs = StartRenderRecorders(out var names);
            for (var f = 0; f < 12; f++) yield return null;
            var counts = MenuV6Budget.Measure(stone.Root, stone);
            sb.Append(first ? "" : ", ").Append(Q(label)).Append(": {");
            for (var i = 0; i < names.Count; i++)
            {
                var v = recs[i].Valid ? recs[i].LastValue.ToString(CultureInfo.InvariantCulture) : "null";
                sb.Append(Q(names[i])).Append(": ").Append(v).Append(", ");
                recs[i].Dispose();
            }

            // P6: the Game view's own statistics (the Stats overlay's numbers; Editor-only, the frame just rendered)
            sb.Append("\"unityStats\": ").Append(EditorStats()).Append(", ");
            sb.Append("\"counts\": ").Append(MenuV6Budget.Json(counts));
            if (audit) sb.Append(", \"audit\": ").Append(BatchAudit(stone.Root));
            sb.Append('}');
            if (story && stone.Dread != null) stone.Dread.StopStory();
            MenuV6Clock.Unfreeze();
        }

        /// <summary>
        /// P6 (the P5 landing: "Batches Count" and "Draw Calls Count" came back null in the Editor): the render counters this
        /// Editor actually publishes, found by name (ProfilerRecorderHandle.GetAvailable) whatever their category — every
        /// counter whose name has "Batch", "Draw Call" or "SetPass", and the triangle / vertex counts — plus P5's three names
        /// when missing (null in the JSON = this Editor has no such counter).
        /// </summary>
        static ProfilerRecorder[] StartRenderRecorders(out List<string> names)
        {
            names = new List<string>();
            var cats = new List<ProfilerCategory>();
            try
            {
                var handles = new List<ProfilerRecorderHandle>();
                ProfilerRecorderHandle.GetAvailable(handles);
                foreach (var h in handles)
                {
                    var d = ProfilerRecorderHandle.GetDescription(h);
                    var n = d.Name;
                    if (string.IsNullOrEmpty(n) || names.Contains(n)) continue;
                    var want = n.IndexOf("Batch", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               n.IndexOf("Draw Call", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               n.IndexOf("SetPass", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               n == "Triangles Count" || n == "Vertices Count";
                    if (!want) continue;
                    names.Add(n);
                    cats.Add(d.Category);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WRLDZ MenuV6Capture] render counters: " + ex.Message);
            }

            foreach (var n in new[] { "Batches Count", "SetPass Calls Count", "Draw Calls Count", "Triangles Count", "Vertices Count" })
                if (!names.Contains(n))
                {
                    names.Add(n);
                    cats.Add(ProfilerCategory.Render);
                }

            var recs = new ProfilerRecorder[names.Count];
            for (var i = 0; i < names.Count; i++) recs[i] = ProfilerRecorder.StartNew(cats[i], names[i], 16);
            return recs;
        }

        /// <summary>P6: the Game view's statistics for the frame just rendered (UnityStats: what the Stats overlay shows).</summary>
        static string EditorStats()
        {
            try
            {
                return "{\"drawCalls\": " + UnityStats.drawCalls + ", \"setPassCalls\": " + UnityStats.setPassCalls +
                       ", \"dynamicBatches\": " + UnityStats.dynamicBatches + ", \"dynamicBatchedDrawCalls\": " +
                       UnityStats.dynamicBatchedDrawCalls + ", \"staticBatches\": " + UnityStats.staticBatches +
                       ", \"instancedBatches\": " + UnityStats.instancedBatches + ", \"triangles\": " + UnityStats.triangles +
                       ", \"vertices\": " + UnityStats.vertices + "}";
            }
            catch (Exception ex)
            {
                return Q("unavailable: " + ex.Message);
            }
        }

        /// <summary>
        /// P6: per canvas under <paramref name="root"/> (the Stone's canvas and its nested ones: the crack layers), the
        /// graphics it draws in draw order (hierarchy order; disabled, culled and culled-transparent ones left out) and the
        /// number of runs of one (material, texture) — every change is a possible new batch, every stencil mask adds its pop:
        /// an upper bound on that canvas's batches (UGUI also merges runs that do not overlap) — and the stage layers that
        /// start the most runs. JSON.
        /// </summary>
        static string BatchAudit(Transform root)
        {
            var I = CultureInfo.InvariantCulture;
            var order = new List<Canvas>();
            var byCanvas = new Dictionary<Canvas, List<Graphic>>();
            if (root != null)
                foreach (var g in root.GetComponentsInChildren<Graphic>(false))
                {
                    if (g == null || !g.enabled || !g.gameObject.activeInHierarchy) continue;
                    var cr = g.canvasRenderer;
                    if (cr == null || cr.cull) continue;
                    if (cr.cullTransparentMesh && g.color.a <= .002f) continue;
                    var cv = g.canvas;
                    if (cv == null) continue;
                    if (!byCanvas.TryGetValue(cv, out var l))
                    {
                        byCanvas[cv] = l = new List<Graphic>();
                        order.Add(cv);
                    }

                    l.Add(g);
                }

            var layers = new Dictionary<string, int>();
            var sb = new StringBuilder("{\"canvases\": [");
            var total = 0;
            for (var c = 0; c < order.Count; c++)
            {
                var list = byCanvas[order[c]];
                Material lastM = null;
                Texture lastT = null;
                var runs = 0;
                var masks = 0;
                foreach (var g in list)
                {
                    var m = g.materialForRendering;
                    var t = g.mainTexture;
                    if (runs == 0 || m != lastM || t != lastT)
                    {
                        runs++;
                        var key = LayerKey(g.transform, root);
                        layers[key] = (layers.TryGetValue(key, out var k) ? k : 0) + 1;
                    }

                    lastM = m;
                    lastT = t;
                    var mk = g.GetComponent<Mask>();
                    if (mk != null && mk.enabled) masks++;
                }

                total += runs + masks;
                sb.Append(c == 0 ? "" : ", ").Append("{\"canvas\": ").Append(Q(order[c].name)).Append(", \"graphics\": ").Append(list.Count)
                    .Append(", \"runs\": ").Append(runs).Append(", \"maskPops\": ").Append(masks).Append('}');
            }

            var top = new List<KeyValuePair<string, int>>(layers);
            top.Sort((a, b) => b.Value.CompareTo(a.Value));
            sb.Append("], \"runsTotal\": ").Append(total.ToString(I)).Append(", \"topLayers\": {");
            for (var i = 0; i < top.Count && i < 16; i++)
                sb.Append(i == 0 ? "" : ", ").Append(Q(top[i].Key)).Append(": ").Append(top[i].Value);
            sb.Append("}}");
            return sb.ToString();
        }

        /// <summary>The graphic's first two ancestors under <paramref name="root"/> ("Stage/Rig_torch"), for the audit.</summary>
        static string LayerKey(Transform t, Transform root)
        {
            var names = new List<string>();
            for (var x = t; x != null && x != root; x = x.parent) names.Add(x.name);
            names.Reverse();
            return names.Count == 0 ? "(root)" : names.Count == 1 ? names[0] : names[0] + "/" + names[1];
        }

        /// <summary>
        /// P6 (BUILD_PLAN §6 P5 step 7, SPEC §v2.6 ≤ 25 batches / ≤ 150 animated quads; the P5 landing measured SetPass 81-165):
        /// the budget before / after in this one session. For both plans the Stone is built twice — P5's structure
        /// (CrackLayer.MergeGaps and MenuV6Budget.CullOn off: one stencil mask per crack net, every alpha-0 layer submitted) and
        /// P6's — and profiled at the same three frozen frames as P5 (rest 2.8, the first omen 19.268, the story's sky-lid
        /// 13.6), each with the counters, the Game view's statistics, the counts and the draw-order audit. budget_p6.json.
        /// The switches are put back on whatever happens.
        /// </summary>
        IEnumerator P6Budget()
        {
            var sb = new StringBuilder("{");
            var firstLay = true;
            foreach (var (w, h, lay) in new[] { (1920, 1080, "land"), (1080, 2340, "port") })
            {
                yield return SetSize(w, h);
                sb.Append(firstLay ? "" : ",").Append("\n  ").Append(Q(lay)).Append(": {");
                firstLay = false;
                var firstMode = true;
                foreach (var (mode, on) in new[] { ("p5", false), ("p6", true) })
                {
                    CrackLayer.MergeGaps = on;
                    MenuV6Budget.CullOn = on;
                    try
                    {
                        var menu = Rebuild();
                        yield return Wait(.8f);
                        var stone = menu != null ? menu.Stone : null;
                        if (stone == null)
                        {
                            _notes.Add("p6 budget " + lay + " " + mode + ": the legacy menu built");
                            continue;
                        }

                        sb.Append(firstMode ? "" : ",").Append("\n    ").Append(Q(mode)).Append(": {");
                        firstMode = false;
                        yield return Profile(stone, "rest", 2.8, false, sb, true, true);
                        yield return Profile(stone, "omen", 19.268, false, sb, false, true);
                        yield return Profile(stone, "story_skylid", 13.6, true, sb, false, true);
                        sb.Append('}');
                    }
                    finally
                    {
                        CrackLayer.MergeGaps = true;
                        MenuV6Budget.CullOn = true;
                    }
                }

                sb.Append('}');
            }

            sb.Append("\n}\n");
            try { File.WriteAllText(Path.Combine(_out, "budget_p6.json"), sb.ToString()); }
            catch (Exception ex) { _notes.Add("budget_p6.json: " + ex.Message); }
            Rebuild();
            yield return Wait(.4f);
        }

        /// <summary>P5: the live title (its fog) at raw 24.9 / 25 (v63_portrait_03 / 05, v63_title 24.9); the menu is torn
        /// down first (its opaque canvas sorts above the title's 49).</summary>
        IEnumerator TitleFogShots(MenuLayoutKind kind, string lay)
        {
            ClearMenu();
            RectTransform tc = null;
            TitleStage ts = null;
            try
            {
                tc = WrldzTheme.Canvas("TitleCaptureCanvas", 49, aspect: true);
                ts = TitleStage.Build(tc, kind, new TitleStage.Options { Video = false, StartRaw = TitleStage.GenEndRaw });
            }
            catch (Exception ex)
            {
                _notes.Add("p5 " + lay + " title: " + ex.Message);
            }

            if (ts != null)
            {
                if (ts.Fog == null) _notes.Add("p5 " + lay + " title: no live fog");
                foreach (var raw in new[] { 24.9, 25.0 })
                {
                    ts.Freeze(raw);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Shot("p5_" + lay + "_title_raw" + raw.ToString("0.0", CultureInfo.InvariantCulture), 1);
                }
            }

            if (tc != null) Destroy(tc.gameObject);
            yield return null;
        }

        /// <summary>
        /// P7 (the P6 landing's touch-ups), for 1920×1080 and 1080×2340: the story beat's sky-lid at 12.8 / 13.6 / 14.3 (the
        /// portrait name must end before it: its column, label size and the sky-lid rect go to the notes), then the title built
        /// fresh at raw 24.9 / 25 (its fog's first frames), again deliberately early ("held": the gate as while a variant still
        /// compiles, <see cref="CelSmokeVariants.ForceNotReady"/>, because this Editor's cache already holds both variants and a
        /// real first compile cannot be re-staged: nothing of the fog may show, cyan px 0 and drawn zero), and again once both
        /// variants report compiled (≤ 10 s: the quad is drawn again, inside the strip). Every title still counts its pure-cyan
        /// pixels (the Editor's async-compile placeholder, 0,255,255) and notes the fog's quad (held / drawn) and MenuCelSmoke's
        /// two variants (compiled or not). The menu is rebuilt at rest afterwards.
        /// </summary>
        IEnumerator Q2Shots()
        {
            PuzzleMenu.ForceOff = false;
            try
            {
                var e = Q2ShotsBody();
                while (e.MoveNext()) yield return e.Current;
            }
            finally
            {
                PuzzleMenu.ForceOff = true;
                MenuV6Clock.Unfreeze();
            }
        }

        IEnumerator Q2ShotsBody()
        {
            var I = CultureInfo.InvariantCulture;
            foreach (var (w, h, lay) in new[] { (1920, 1080, "land"), (1080, 2340, "port") })
            {
                yield return SetSize(w, h);
                var menu = Rebuild();
                yield return Wait(1.2f);
                var t0 = Time.realtimeSinceStartup;
                while (ShaderUtil.anythingCompiling && Time.realtimeSinceStartup - t0 < 30f) yield return null;
                MenuV6Clock.Freeze(6f);
                yield return null;
                yield return new WaitForEndOfFrame();
                Shot("q2_" + lay + "_menu_icon", 1);
                MenuV6Clock.Unfreeze();
                var bagBtn = Find(menu.MenuCanvas, "Dest_BAG");
                if (bagBtn == null)
                {
                    _notes.Add("q2 " + lay + ": no Dest_BAG");
                    continue;
                }

                Click(bagBtn.gameObject);
                yield return null;
                var bag = menu.Bag;
                if (bag == null)
                {
                    _notes.Add("q2 " + lay + ": BAG did not open the 3D bag (the ledger sheet instead?)");
                    continue;
                }

                t0 = Time.realtimeSinceStartup;
                while (ShaderUtil.anythingCompiling && Time.realtimeSinceStartup - t0 < 30f) yield return null;
                _notes.Add("q2 " + lay + ": owner pack " + bag.OwnerPack + ", grid " + bag.Grid + ", things " + bag.ThingCount +
                           ", texture " + (bag.Texture != null ? bag.Texture.width + "x" + bag.Texture.height : "none"));
                var dir = Path.Combine(_out, "q2_bag_" + lay);
                var seq = lay == "land";
                if (seq) Directory.CreateDirectory(dir);
                var n = 0;
                for (var i = 0; i <= 90; i++)
                {
                    var u = i / 30f;
                    bag.ClockOverride = u;
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    if (seq) Frame(Path.Combine(dir, (n++).ToString("000") + ".jpg"));
                    foreach (var k in new[] { .3f, .8f, 1.2f, 1.6f, 1.9f, 2.4f, 3.0f })
                        if (Mathf.Abs(u - k) < .017f)
                            Shot("q2_" + lay + "_open_t" + k.ToString("0.0", I), 1);
                }

                _notes.Add("q2 " + lay + " labels: " + bag.LabelReport());

                foreach (var kind in new[] { "box", "deck", "artifact" })
                {
                    if (!bag.SelectKind(kind))
                    {
                        _notes.Add("q2 " + lay + ": nothing of kind " + kind);
                        continue;
                    }

                    for (var f = 0; f < 20; f++) yield return null;   // the selection's lift eases in
                    yield return new WaitForEndOfFrame();
                    Shot("q2_" + lay + "_select_" + kind, 1);
                }

                bag.SelectKind("none");
                bag.Close();
                for (var i = 0; i <= 54; i++)
                {
                    bag.ClockOverride = Mathf.Max(0f, 3f * (1f - i / 54f));   // Q5: the master time runs back down after CLOSE
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    if (seq) Frame(Path.Combine(dir, (n++).ToString("000") + ".jpg"));
                    if (i == 15 || i == 33) Shot("q2_" + lay + "_close_t" + (i / 30f).ToString("0.0", I), 1);
                }

                bag.ClockOverride = null;
                yield return Wait(.6f);
                _notes.Add("q2 " + lay + ": after CLOSE the bag is " + (menu.Bag == null ? "gone" : "still open"));
            }
        }

        string _mapFail;

        /// <summary>Q5d (owner 2026-11-02: "Update the menu assets on the overworld to be more consistent with the new stuff"):
        /// the map's HUD in this Play session. First today's dock as the bootstrap built it (PuzzleMenu.ForceOff is still set
        /// from the Q-shots: the Stone's chrome); then the universe's (the shipped state) rebuilt at 1920×1080 and 1080×2340,
        /// with a hover and STORY's sheet; last the Eye's flash into the universe main menu (the session ends there).</summary>
        IEnumerator Q5dMapShots()
        {
            yield return WaitDock(15f);
            if (!DockReady())
            {
                _mapFail = "Overworld: no dock within 15 s (" +
                           (FindAnyObjectByType<OverworldUI>() != null ? "OverworldUI up" : "no OverworldUI") + ")";
                yield break;
            }

            var glass = GameObject.Find("MenuGlass").transform;
            var eye = GameObject.Find("MainMenuEye").transform;
            _notes.Add("q5d land stone dock: " + DockArt(glass, eye));
            yield return ShotEof("q5d_land_dock_stone");
            PuzzleMenu.ForceOff = false;   // the shipped state: CosmosPaint.UniverseOn
            try
            {
                foreach (var (w, h, lay) in new[] { (1920, 1080, "land"), (1080, 2340, "port") })
                {
                    yield return SetSize(w, h);
                    RebuildOverworld();
                    yield return WaitDock(10f);
                    if (!DockReady())
                    {
                        _mapFail = (_mapFail == null ? "" : _mapFail + "; ") + "Overworld " + lay + ": the dock did not rebuild";
                        continue;
                    }

                    yield return Wait(1.0f);   // the dock's sky builds once the band has its height
                    glass = GameObject.Find("MenuGlass").transform;
                    eye = GameObject.Find("MainMenuEye").transform;
                    var hud = GameObject.Find("HudRoot");
                    _notes.Add("q5d " + lay + " dock: " + DockArt(glass, eye) + "; plate " + (glass.Find("CosmosDock") != null) +
                               ", sky " + (glass.Find("SlateSky") != null) + ", crest " + (glass.Find("EyeCrest") != null) +
                               ", cosmos " + CosmosPaint.On(glass) + ", labels " + DockLabels(glass));
                    yield return ShotEof("q5d_" + lay + "_dock");
                    Rects("q5d_" + lay + "_dock", hud != null ? hud.transform : null);

                    var bagNav = Find(glass, "Nav_Bag");
                    var bagArt = bagNav != null ? bagNav.Find("Art") : null;
                    if (bagArt != null)
                    {
                        var pe = new PointerEventData(EventSystem.current);
                        ExecuteEvents.Execute(bagArt.gameObject, pe, ExecuteEvents.pointerEnterHandler);
                        yield return Wait(.5f);
                        yield return ShotEof("q5d_" + lay + "_dock_hover");
                        ExecuteEvents.Execute(bagArt.gameObject, pe, ExecuteEvents.pointerExitHandler);
                        yield return Wait(.3f);
                    }

                    if (Tap(Find(glass, "Nav_Compass")))
                    {
                        yield return Wait(1.6f);
                        yield return ShotEof("q5d_" + lay + "_compass");
                        var near = GameObject.Find("CompassNearby");
                        _notes.Add("q5d " + lay + " dock COMPASS: " +
                                   (near != null && near.activeInHierarchy ? "nearby up" : "nearby closed"));
                        Tap(Find(glass, "Nav_Compass"));
                        yield return Wait(.4f);
                    }

                    // Q9j: the map's STORY button and the sheet it opens (closed after); its failures are notes
                    if (!string.IsNullOrEmpty(_phase) && _phase.StartsWith("q9") && string.CompareOrdinal(_phase, "q9j") >= 0)
                        yield return Q9Step("q9j " + lay + " mapstory", Q9jMapStory(lay, hud));
                }

                // Q8: the puzzle button's sky ascent into the universe main menu, landscape (the owner's layout), then portrait
                // after WORLD MAP has brought the map back
                if (!string.IsNullOrEmpty(_phase) && _phase.StartsWith("q") && string.CompareOrdinal(_phase, "q8") >= 0)
                {
                    yield return SetSize(1920, 1080);
                    RebuildOverworld();
                    yield return WaitDock(10f);
                    yield return Wait(1.0f);
                    yield return Q8Ascent("land");
                    if (_mapFail != null) yield break;
                    var menu = FindAnyObjectByType<DuelDiskMenuUI>();
                    var map = menu != null && menu.MenuCanvas != null ? Find(menu.MenuCanvas, "Hero") : null;
                    if (map == null)
                    {
                        _mapFail = "q8: no WORLD MAP on the menu after the ascent";
                        yield break;
                    }

                    Click(map.gameObject);
                    var tw = Time.realtimeSinceStartup;
                    // Q8b: the descent's far beats too (the far map: the painting alone, its edges into the night, no copies)
                    while (!SkyDescent.Started && Time.realtimeSinceStartup - tw < 20f) yield return null;
                    if (SkyDescent.Started)
                    {
                        var I = CultureInfo.InvariantCulture;
                        try
                        {
                            foreach (var t in new[] { 1.25f, 1.4f, 1.55f, 1.7f, 1.85f, 2.0f })
                            {
                                SkyDescent.ScrubT = t;
                                yield return null;
                                yield return null;
                                yield return new WaitForEndOfFrame();
                                Shot("q8_land_descent_t" + t.ToString("0.00", I), 1);
                            }
                        }
                        finally
                        {
                            SkyDescent.ScrubT = float.NaN;
                        }
                    }

                    while ((SceneManager.GetActiveScene().name != WRLDZ.Core.AppSession.SceneOverworld || SkyDescent.Running) &&
                           Time.realtimeSinceStartup - tw < 25f)
                        yield return null;
                    _notes.Add("q8: WORLD MAP back to " + SceneManager.GetActiveScene().name + " (descent " +
                               (SkyDescent.Running ? "STILL running" : "ended") + ")");
                    yield return SetSize(1080, 2340);
                    RebuildOverworld();
                    yield return WaitDock(10f);
                    yield return Wait(1.0f);
                    yield return Q8Ascent("port");
                    yield break;
                }

                // the Eye: its flash, then the universe main menu
                var eyeGo = GameObject.Find("MainMenuEye");
                if (!Tap(eyeGo != null ? eyeGo.transform : null))
                {
                    _mapFail = (_mapFail == null ? "" : _mapFail + "; ") + "Overworld: no Eye button";
                    yield break;
                }

                var tf = Time.realtimeSinceStartup;   // Q6a: the flash follows the puzzle's 0.55 s zoom
                GameObject flash = null;
                while ((flash = GameObject.Find("EyeOpenFlash")) == null && Time.realtimeSinceStartup - tf < 2f) yield return null;
                yield return null;
                yield return new WaitForEndOfFrame();
                Shot("q5d_port_eye_flash", 1);
                _notes.Add("q5d eye flash " + (flash != null ? "seen" : "not seen") + " after " +
                           (Time.realtimeSinceStartup - tf).ToString("0.00", CultureInfo.InvariantCulture) + " s");
                var tm = Time.realtimeSinceStartup;
                while (SceneManager.GetActiveScene().name != WRLDZ.Core.AppSession.SceneMainMenu && Time.realtimeSinceStartup - tm < 15f)
                    yield return null;
                DuelDiskMenuUI m = null;
                while (m == null && Time.realtimeSinceStartup - tm < 20f)
                {
                    m = FindAnyObjectByType<DuelDiskMenuUI>();
                    yield return null;
                }

                var fm = typeof(DuelDiskMenuUI).GetField("_fromMap", BindingFlags.Instance | BindingFlags.NonPublic);
                var fromMap = m != null && fm != null && (bool)fm.GetValue(m);
                yield return Wait(3.5f);
                _notes.Add("q5d Eye → scene " + SceneManager.GetActiveScene().name + ", fromMap " + fromMap);
                yield return ShotEof("q5d_port_eye_menu");
                if (m == null || !fromMap)
                    _mapFail = (_mapFail == null ? "" : _mapFail + "; ") + "map Eye → " + SceneManager.GetActiveScene().name +
                               (m == null ? " (no menu)" : " (fromMap False)");
            }
            finally
            {
                PuzzleMenu.ForceOff = true;
            }
        }

        /// <summary>Q9j: the map with its STORY button over the dock's right end (q9j_&lt;lay&gt;_mapstory.png + rects of the HUD),
        /// then the sheet a tap opens (q9j_&lt;lay&gt;_mapstory_open.png + rects of the map shell's sheet: CHALLENGES when a reward
        /// is ready, else STORY &amp; SEASON), then closed. Anything missing is a note, never an exception.</summary>
        IEnumerator Q9jMapStory(string lay, GameObject hud)
        {
            yield return Wait(.5f);   // NEARBY's close has played out (STORY steps aside while it is up)
            var name = "q9j_" + lay + "_mapstory";
            var story = hud != null ? Find(hud.transform, "Nav_Story") : null;
            if (story == null || !story.gameObject.activeInHierarchy)
            {
                _notes.Add(name + ": " + (story == null ? "NO Nav_Story on the HUD" : "Nav_Story is hidden") + "; no STORY shots");
                yield break;
            }

            var art = Find(story, "Art");
            var artImg = art != null ? art.GetComponent<Image>() : null;
            var badge = Find(story, "ReadyBadge");
            var badgeN = badge != null ? Find(badge, "N") : null;
            var badgeT = badgeN != null ? badgeN.GetComponent<Text>() : null;
            var label = Find(story, "Label");
            var labelT = label != null ? label.GetComponent<Text>() : null;
            var badgeUp = badge != null && badge.gameObject.activeInHierarchy;
            _notes.Add(name + ": art " + (artImg != null && artImg.sprite != null ? artImg.sprite.name : "none") +
                       ", caption " + (labelT != null ? labelT.text : "-") +
                       ", badge " + (badgeUp ? (badgeT != null ? badgeT.text : "?") : "hidden") +
                       ", cosmos " + CosmosPaint.On(story));
            yield return ShotEof(name);
            Rects(name, hud.transform);

            if (!Tap(story))
            {
                _notes.Add(name + ": no Button under Nav_Story");
                yield break;
            }

            yield return Wait(2.8f);   // the sheet's own entrance (as Q9Sheet waits)
            var shell = OverlayShell();
            var host = shell != null ? shell.ModalHost : null;
            var open = name + "_open";
            _notes.Add(open + " (" + (badgeUp ? "badge up: CHALLENGES expected" : "no badge: STORY expected") + "): " +
                       (host != null && host.childCount > 0 ? Q9Probe(host) : "NO sheet under the map's shell"));
            yield return ShotEof(open);
            Rects(open, host != null ? host : hud.transform);

            if (shell != null) shell.ClearOverlays();   // as the sheet's BACK ends on the map (the overlay shell hides)
            yield return Wait(.6f);
            _notes.Add(name + " closed: shell " + (shell != null && shell.Root != null && shell.Root.gameObject.activeSelf ? "STILL up" : "down") +
                       ", STORY " + (story != null && story.gameObject.activeInHierarchy ? "back" : "not shown"));
        }

        /// <summary>Q8 (owner 2026-11-09): the map's puzzle button -> the sky ascent -> the universe main menu, in this layout: the
        /// dock just before (q8_&lt;lay&gt;_dock.png), the ascent's beats held one by one (q8_&lt;lay&gt;_ascent_s*.png: s from the
        /// tap), then real time through the flash and the load, and the menu's puzzle flying apart as the white clears
        /// (q8_&lt;lay&gt;_reveal_*.png: s after the hold ended).</summary>
        IEnumerator Q8Ascent(string lay)
        {
            var I = CultureInfo.InvariantCulture;
            var eyeGo = GameObject.Find("MainMenuEye");
            yield return ShotEof("q8_" + lay + "_dock");
            var hud = GameObject.Find("HudRoot");
            Rects("q8_" + lay + "_dock", hud != null ? hud.transform : null);
            if (!Tap(eyeGo != null ? eyeGo.transform : null))
            {
                _mapFail = "q8 " + lay + ": no puzzle button";
                yield break;
            }

            var t0 = Time.realtimeSinceStartup;
            while (!SkyAscent.Running && Time.realtimeSinceStartup - t0 < 2f) yield return null;
            if (!SkyAscent.Running)
            {
                _mapFail = "q8 " + lay + ": the sky ascent never started (scene " + SceneManager.GetActiveScene().name + ")";
                yield break;
            }

            try
            {
                foreach (var s in new[] { 0f, .25f, .5f, .75f, 1f, 1.25f, 1.5f, 1.75f, 1.9f, 1.97f, 2.03f, 2.07f })
                {
                    SkyAscent.ScrubT = s;
                    yield return null;
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Shot("q8_" + lay + "_ascent_s" + s.ToString("0.00", I), 1);
                    if (Mathf.Approximately(s, 1f) || Mathf.Approximately(s, 1.9f))
                        _notes.Add("q8 " + lay + " ascent s " + s.ToString("0.00", I) + ": lifted " + SkyAscent.Lifted + ", map scale " +
                                   SkyAscent.MapScale.ToString("0.000", I) + ", pitch " + SkyAscent.PitchY.ToString("0.000", I));
                }
            }
            finally
            {
                SkyAscent.ScrubT = float.NaN;
            }

            // real time from here: the flash's peak, the menu's load under the white, the hold, the reveal
            var tm = Time.realtimeSinceStartup;
            while (SceneManager.GetActiveScene().name != WRLDZ.Core.AppSession.SceneMainMenu && Time.realtimeSinceStartup - tm < 15f)
                yield return null;
            var tl = Time.realtimeSinceStartup;
            while (SkyAscent.Holding && Time.realtimeSinceStartup - tl < 8f) yield return null;
            var te = Time.realtimeSinceStartup;
            _notes.Add("q8 " + lay + ": scene " + SceneManager.GetActiveScene().name + " " + (tl - tm).ToString("0.00", I) +
                       " s after the scrub; the white held " + (te - tl).ToString("0.00", I) + " s more" +
                       (SkyAscent.Holding ? " (STILL holding)" : ""));
            foreach (var dt in new[] { 0f, .1f, .2f, .35f, .55f, .8f, 1.2f, 2f })
            {
                while (Time.realtimeSinceStartup - te < dt) yield return null;
                yield return new WaitForEndOfFrame();
                Shot("q8_" + lay + "_reveal_" + dt.ToString("0.00", I), 1);
            }

            var m = FindAnyObjectByType<DuelDiskMenuUI>();
            var fm = typeof(DuelDiskMenuUI).GetField("_fromMap", BindingFlags.Instance | BindingFlags.NonPublic);
            var fromMap = m != null && fm != null && (bool)fm.GetValue(m);
            var rig = m != null && m.Stone != null ? m.Stone.Puzzle : null;
            _notes.Add("q8 " + lay + ": menu " + (m != null) + ", fromMap " + fromMap + ", rig " +
                       (rig == null ? "none" : rig.Current + (rig.Busy ? " busy" : " settled") + (rig.Drawn ? ", drawn" : ", NOT drawn")) +
                       ", ascent " + (SkyAscent.Running ? "STILL running" : "gone"));
            if (m == null || !fromMap)
                _mapFail = (_mapFail == null ? "" : _mapFail + "; ") + "q8 " + lay + ": puzzle button -> " +
                           SceneManager.GetActiveScene().name + (m == null ? " (no menu)" : " (fromMap False)");
        }

        IEnumerator ShotEof(string name)
        {
            yield return null;
            yield return new WaitForEndOfFrame();   // the map's canvases are Screen Space Overlay: drawn at end of frame
            Shot(name, 1);
        }

        static bool DockReady()
        {
            var glass = GameObject.Find("MenuGlass");
            var eye = GameObject.Find("MainMenuEye");
            if (glass == null || eye == null) return false;
            foreach (var n in new[] { "Nav_MainDeck", "Nav_Bag", "Nav_Compass", "Nav_Settings" })
                if (Find(glass.transform, n) == null) return false;
            return ((RectTransform)eye.transform).anchoredPosition.x > 32f;   // RelayoutDeckChipAndEyeNextFrame has placed it
        }

        IEnumerator WaitDock(float timeout)
        {
            var t0 = Time.realtimeSinceStartup;
            while (!DockReady() && Time.realtimeSinceStartup - t0 < timeout) yield return null;
            yield return Wait(1.2f);   // the player / NPC figure stages render into their RTs a frame later
            var t1 = Time.realtimeSinceStartup;
            while (ShaderUtil.anythingCompiling && Time.realtimeSinceStartup - t1 < 30f) yield return null;
        }

        /// <summary>Tear the map down and build it again for the current size, as OverworldBootstrap does.</summary>
        static void RebuildOverworld()
        {
            var s = OverlayShell();
            if (s != null) s.ClearOverlays();
            foreach (var n in new[] { "OverworldHost", "OverworldMapCanvas", "OverworldHudCanvas", "OverworldCanvas" })
                for (var guard = 0; guard < 8; guard++)
                {
                    var go = GameObject.Find(n);
                    if (go == null) break;
                    DestroyImmediate(go);
                }

            new GameObject("OverworldHost").AddComponent<OverworldUI>().Build();
        }

        static MenuShell OverlayShell()
        {
            foreach (var sh in FindObjectsByType<MenuShell>(FindObjectsSortMode.None))
                if (sh != null && sh.OverlayOnly) return sh;
            return null;
        }

        static bool Tap(Transform root)
        {
            var b = root != null ? root.GetComponentInChildren<Button>(true) : null;
            if (b == null) return false;
            b.onClick.Invoke();
            return true;
        }

        /// <summary>Which sprite each dock control wears (proves the art swap in session.json).</summary>
        static string DockArt(Transform glass, Transform eye)
        {
            string Of(Transform t)
            {
                var b = t != null ? t.GetComponentInChildren<Button>(true) : null;
                var img = b != null ? b.targetGraphic as Image : null;
                return img == null ? "none" : img.sprite != null ? img.sprite.name : "no sprite";
            }

            var gi = glass != null ? glass.GetComponent<Image>() : null;
            return "glass " + (gi != null && gi.sprite != null ? gi.sprite.name : "none") +
                   " · deck " + Of(Find(glass, "Nav_MainDeck")) + " · bag " + Of(Find(glass, "Nav_Bag")) +
                   " · compass " + Of(Find(glass, "Nav_Compass")) + " · settings " + Of(Find(glass, "Nav_Settings")) +
                   " · eye " + Of(eye);
        }

        static string DockLabels(Transform glass)
        {
            var sb = new StringBuilder();
            foreach (var n in new[] { "Nav_MainDeck", "Nav_Bag", "Nav_Compass", "Nav_Settings" })
            {
                var nav = Find(glass, n);
                var l = nav != null ? nav.Find("Label") : null;
                var t = l != null ? l.GetComponent<Text>() : null;
                sb.Append(t != null ? t.text : "-").Append(' ');
            }

            return sb.ToString().Trim();
        }

        IEnumerator Q4Shots()
        {
            PuzzleMenu.ForceOff = false;
            try
            {
                foreach (var (w, h, lay) in new[] { (1920, 1080, "land"), (1080, 2340, "port") })
                {
                    yield return SetSize(w, h);
                    foreach (var (ctl, rid) in new[] { ("Dest_DECK", "deck"), ("Dest_BAZAAR", "bazaar"), ("Tert_VIEW", "view"),
                                 ("Tert_SET", "set") })
                    {
                        var menu = Rebuild();
                        yield return Wait(1.6f);
                        var t0 = Time.realtimeSinceStartup;
                        while (ShaderUtil.anythingCompiling && Time.realtimeSinceStartup - t0 < 30f) yield return null;
                        var b = Find(menu.MenuCanvas, ctl);
                        if (b == null)
                        {
                            _notes.Add("q4 " + lay + ": no " + ctl);
                            continue;
                        }

                        Click(b.gameObject);
                        yield return Wait(2.2f);
                        var sheet = Find(menu.MenuCanvas, "Popover_Recess_" + rid);   // the ledger host (OpenV6Sheet)
                        // Q4b: which frame the opened screen wears (the cosmos slate, the false door, the hieroglyph panel)
                        var frame = "?";
                        foreach (var shell in FindObjectsByType<WRLDZ.UI.Shell.MenuShell>(FindObjectsSortMode.None))
                        {
                            if (shell == null || !shell.OverlayOnly) continue;
                            foreach (var pm in shell.GetComponentsInChildren<RectTransform>(false))
                                if (pm.name.StartsWith("PhoneMenu_") || pm.name.StartsWith("DeckHall"))
                                {
                                    frame = pm.name + (pm.Find("CosmosSlate") != null ? " [cosmos slate]" : pm.GetComponentInChildren<WRLDZ.UI.MenuV6.FalseDoorFrame>(true) != null ? " [false door]" : " [other]");
                                    break;
                                }
                        }

                        _notes.Add("q4 " + lay + " " + ctl + ": one tap -> " +
                                   (sheet != null && sheet.gameObject.activeInHierarchy ? "the LEDGER sheet (two taps)" : "its screen") + "; frame " + frame);
                        Shot("q4_" + lay + "_tap_" + ctl, 1);
                    }

                    // Q4e: the slate's EVENTS line opens Mr. Referobot's CHALLENGES board
                    if (string.CompareOrdinal(_phase, "q4e") >= 0)
                    {
                        var menu = Rebuild();
                        yield return Wait(2.4f);
                        var link = Find(menu.MenuCanvas, "Link_Event");
                        if (link == null) _notes.Add("q4e " + lay + ": no Link_Event");
                        else
                        {
                            var lb = link.GetComponent<Button>();
                            if (lb != null) lb.onClick.Invoke();
                            yield return Wait(2.6f);
                            var open = "?";
                            foreach (var shell in FindObjectsByType<WRLDZ.UI.Shell.MenuShell>(FindObjectsSortMode.None))
                                if (shell != null && shell.OverlayOnly)
                                    foreach (var pm in shell.GetComponentsInChildren<RectTransform>(false))
                                        if (pm.name.StartsWith("PhoneMenu_"))
                                        {
                                            open = pm.name;
                                            break;
                                        }

                            _notes.Add("q4e " + lay + " EVENTS line -> " + open);
                            Shot("q4e_" + lay + "_challenges", 1);
                        }
                    }
                }

                // Q4c: VIEW enters Zone Mode with the player's own cards; seat a few and look at the stage
                if (_phase.StartsWith("q4c") || string.CompareOrdinal(_phase, "q4c") > 0)
                    foreach (var (w, h, lay) in new[] { (1920, 1080, "land"), (1080, 2340, "port") })
                    {
                        yield return SetSize(w, h);
                        var menu = Rebuild();
                        yield return Wait(1.6f);
                        var b = Find(menu.MenuCanvas, "Tert_VIEW");
                        if (b == null) continue;
                        Click(b.gameObject);
                        yield return Wait(4f);
                        var s = WRLDZ.UI.Eldritch.ZoneModeSession.Active;
                        var panel = s != null && s.CanvasRoot != null
                            ? s.CanvasRoot.GetComponentInChildren<WRLDZ.UI.Eldritch.ZoneViewPanel>(true) : null;
                        _notes.Add("q4c " + lay + " VIEW: zone " + (s != null ? s.ZoneTitle : "NONE") + ", panel " +
                                   (panel != null ? "owned " + panel.OwnedCount + ", bound " + panel.Bound : "NONE"));
                        Shot("q4c_" + lay + "_view_open", 1);
                        if (panel != null)
                        {
                            var db = WRLDZ.Data.CardDatabase.Load();
                            var inv = WRLDZ.Core.AppSession.Ensure().Account?.inventory;
                            var n = 0;
                            var seen = new HashSet<int>();
                            if (db != null && inv != null && inv.storageBoxes != null)
                                foreach (var box in inv.storageBoxes)
                                {
                                    if (box?.stacks == null) continue;
                                    foreach (var st in box.stacks)
                                    {
                                        if (n >= 4 || st == null || !seen.Add(st.cardId)) continue;
                                        var d = db.Get(st.cardId);
                                        if (d == null || !(d.IsMonster || n == 3)) continue;
                                        panel.Seat(d);
                                        n++;
                                    }
                                }

                            yield return Wait(3f);
                            _notes.Add("q4c " + lay + " VIEW seated " + panel.Seated + " · last " + panel.LastSeated);
                            Shot("q4c_" + lay + "_view_seated", 1);

                            // Q4e: the wrist hub in VIEW: a VIEW row (no DUEL HERE) and the zone line "Zone Mode · View"
                            if (string.CompareOrdinal(_phase, "q4e") >= 0 && s != null)
                            {
                                s.OnHubTapped();
                                yield return Wait(1.6f);
                                var hub = s.HubMenu;
                                var rows = new List<string>();
                                if (hub != null)
                                    foreach (var tx in hub.GetComponentsInChildren<Text>(false))
                                        if (tx != null && !string.IsNullOrEmpty(tx.text) && tx.text.Length < 40) rows.Add(tx.text);
                                _notes.Add("q4e " + lay + " VIEW hub: " + (hub != null ? string.Join(" | ", rows) : "NONE"));
                                Shot("q4e_" + lay + "_view_hub", 1);
                                if (s.HubMenu != null) s.OnHubTapped();
                                yield return Wait(.6f);
                            }
                        }

                        if (s != null) s.Exit();
                        yield return Wait(1.5f);

                        // Q4d: a tablet's pull, shown (ten cards from the player's own boxes, as a pull would land)
                        menu = Rebuild();
                        yield return Wait(1.2f);
                        var ids = new List<int>();
                        var inv2 = WRLDZ.Core.AppSession.Ensure().Account?.inventory;
                        if (inv2 != null && inv2.storageBoxes != null)
                            foreach (var box in inv2.storageBoxes)
                                if (box?.stacks != null)
                                    foreach (var st in box.stacks)
                                        if (st != null && ids.Count < 10 && !ids.Contains(st.cardId))
                                            ids.Add(st.cardId);
                        var rv = WRLDZ.UI.MenuV6.TabletReveal.Show(menu.MenuCanvas, "LOB", ids);
                        yield return Wait(2.2f);
                        _notes.Add("q4d " + lay + " tablet reveal: " + (rv != null ? rv.CardCount + " cards, dealt " + rv.Dealt : "NONE"));
                        Shot("q4d_" + lay + "_tablet", 1);
                        if (rv != null) rv.Close();
                        yield return Wait(.5f);
                    }

                // Q5a (owner 2026-11-02): the map's sheets in the cosmos slate with their own sky, the Tear prompt's lens gate,
                // the false doors' cosmos dress (FOLD here; CHOOSE YOUR DUEL in the q1 shots), the WORLD MAP card's frame
                if (string.CompareOrdinal(_phase, "q5a") >= 0)
                    foreach (var (w, h, lay) in new[] { (1920, 1080, "land"), (1080, 2340, "port") })
                    {
                        yield return SetSize(w, h);
                        var menu = Rebuild();
                        yield return Wait(2.6f);
                        var niche = menu.MenuCanvas.GetComponentInChildren<WRLDZ.UI.MenuV6.CosmosNicheFrame>(true);
                        _notes.Add("q5a " + lay + " WORLD MAP card: " + (niche != null ? "framed " + niche.Framed : "NO FRAME"));
                        Shot("q5a_" + lay + "_menu", 1);

                        // a map-style shell: cosmos host with its own sky (as OverworldUI.EnsureMenuShell sets it)
                        var shell = WRLDZ.UI.Shell.MenuShell.CreateOverlay(85);
                        shell.SetSanctuaryHost(WRLDZ.UI.MenuV6.SanctuaryHost.Cosmos, ownSky: true);
                        shell.ShowOverlay(WRLDZ.UI.Shell.MenuId.StorySeason);
                        yield return Wait(1.6f);
                        var sky = shell.ModalHost != null ? shell.ModalHost.Find("PhoneMenu_STORY/SlateSky") : null;
                        var crest = shell.ModalHost != null ? shell.ModalHost.Find("PhoneMenu_STORY/EyeCrest") : null;
                        _notes.Add("q5a " + lay + " map-shell STORY: sky " + (sky != null) + ", crest " + (crest != null));
                        Shot("q5a_" + lay + "_mapsheet", 1);
                        UnityEngine.Object.Destroy(shell.gameObject);
                        yield return Wait(.4f);

                        var prompt = WRLDZ.UI.ZoneModePrompt.Open(null, "q5a_tear", "Test Tear", null, null, WRLDZ.Core.MapZoneKind.Tear);
                        yield return Wait(1.2f);
                        var lens = prompt != null ? FindText(prompt.transform, "AR LENSES") : false;
                        _notes.Add("q5a " + lay + " Tear prompt: lens gate " + lens);
                        Shot("q5a_" + lay + "_tearprompt", 1);
                        if (prompt != null) UnityEngine.Object.Destroy(prompt);
                        yield return Wait(.4f);

                        menu = Rebuild();
                        yield return Wait(2.4f);
                        var quit = typeof(DuelDiskMenuUI).GetMethod("OpenQuitConfirm",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic |
                            System.Reflection.BindingFlags.Public);
                        if (quit != null) quit.Invoke(menu, null);
                        yield return Wait(2.2f);
                        var door = menu.MenuCanvas.GetComponentInChildren<WRLDZ.UI.MenuV6.FalseDoorFrame>(true);
                        _notes.Add("q5a " + lay + " FOLD: " + (door != null ? "cosmos dress " + door.Cosmos : "no door"));
                        Shot("q5a_" + lay + "_fold", 1);
                    }

                // Q5b: the hub's BAG list and ARTIFACTS (their tabs / chips / caps through the cosmos painters), and a toast
                if (string.CompareOrdinal(_phase, "q5b") >= 0)
                    foreach (var (w, h, lay) in new[] { (1920, 1080, "land"), (1080, 2340, "port") })
                    {
                        yield return SetSize(w, h);
                        foreach (var id in new[] { WRLDZ.UI.Shell.MenuId.Inventory, WRLDZ.UI.Shell.MenuId.Artifacts })
                        {
                            var menu = Rebuild();
                            yield return Wait(2.4f);
                            var open = typeof(DuelDiskMenuUI).GetMethod("OpenHubOverlay",
                                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                            if (open != null) open.Invoke(menu, new object[] { id });
                            yield return Wait(2.6f);
                            var shell = menu.HubShell;
                            var painted = 0;
                            if (shell != null && shell.ModalHost != null)
                                foreach (var sp in shell.ModalHost.GetComponentsInChildren<WRLDZ.UI.MenuV6.SanctuaryPainted>(true))
                                    if (sp != null && (sp.Painter == "CosmosPlatePaint" || sp.Painter == "SectionCap")) painted++;
                            if (shell != null && id == WRLDZ.UI.Shell.MenuId.Artifacts) shell.Toast("Q5b toast · cosmos glass");
                            yield return Wait(.6f);
                            _notes.Add("q5b " + lay + " " + id + ": cosmos plates/caps " + painted);
                            Shot("q5b_" + lay + "_" + id.ToString().ToLowerInvariant(), 1);
                        }
                    }

                // Q5c (owner 2026-11-02, "increase the intricacies of the backpack opening ... to fit the model's design and
                // pockets"): the pack split along its seams (BagSequence)
                if (_phase.StartsWith("q5c")) yield return BagSequence("q5c");

                Rebuild();
            }
            finally
            {
                PuzzleMenu.ForceOff = true;
                MenuV6Clock.Unfreeze();
            }
        }

        /// <summary>Q5c: the 3D bag from the main menu's BAG: the opening frame-stepped to the rim (&lt;tag&gt;_bag_land/*.jpg), each
        /// pocket opened at the rim, all four, the dive into the case, and CLOSE played back to the end, both plans
        /// (&lt;tag&gt;_&lt;lay&gt;_*.png). Q9l (owner 2026-11-12: the backpack's glitches, the brown recolor) runs it again (Q9lBag).</summary>
        IEnumerator BagSequence(string tag)
        {
            foreach (var (w, h, lay) in new[] { (1920, 1080, "land"), (1080, 2340, "port") })
            {
                var I5 = CultureInfo.InvariantCulture;
                yield return SetSize(w, h);
                var menu = Rebuild();
                yield return Wait(1.6f);
                var bagBtn = Find(menu.MenuCanvas, "Dest_BAG");
                if (bagBtn == null)
                {
                    _notes.Add(tag + " " + lay + ": no Dest_BAG");
                    continue;
                }

                Click(bagBtn.gameObject);
                yield return null;
                var bag = menu.Bag;
                if (bag == null)
                {
                    _notes.Add(tag + " " + lay + ": BAG did not open the 3D bag");
                    continue;
                }

                var c0 = Time.realtimeSinceStartup;
                while (ShaderUtil.anythingCompiling && Time.realtimeSinceStartup - c0 < 30f) yield return null;
                _notes.Add(tag + " " + lay + ": owner pack " + bag.OwnerPack + ", pockets " + bag.PocketCount + ", things " +
                           bag.ThingCount);
                var dir = Path.Combine(_out, tag + "_bag_" + lay);
                var seq = lay == "land";
                if (seq) Directory.CreateDirectory(dir);
                var n = 0;
                for (var i = 0; i <= 69; i++)
                {
                    var u = i / 30f;
                    bag.ClockOverride = u;
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    if (seq) Frame(Path.Combine(dir, (n++).ToString("000") + ".jpg"));
                    foreach (var k in new[] { .3f, .8f, 1.2f, 1.5f, 1.8f, 2.3f })
                        if (Mathf.Abs(u - k) < .017f)
                            Shot(tag + "_" + lay + "_open_t" + k.ToString("0.0", I5), 1);
                }

                bag.ClockOverride = BagStage.RimAt;
                yield return Wait(.3f);
                _notes.Add(tag + " " + lay + ": at the rim " + bag.AtRim);
                var pocketNames = new[] { "pocket_fl", "pocket_fr", "pocket_sl", "pocket_sr" };
                foreach (var pocket in pocketNames)
                {
                    if (!bag.SetPocket(pocket, true))
                    {
                        _notes.Add(tag + " " + lay + ": no " + pocket);
                        continue;
                    }

                    yield return Wait(.9f);
                    yield return new WaitForEndOfFrame();   // ScreenCapture mid-frame grabs the Editor window
                    Shot(tag + "_" + lay + "_" + pocket, 1);
                    bag.SetPocket(pocket, false);
                    yield return Wait(.6f);
                }

                foreach (var pocket in pocketNames) bag.SetPocket(pocket, true);
                yield return Wait(.9f);
                yield return new WaitForEndOfFrame();   // ScreenCapture mid-frame grabs the Editor window
                Shot(tag + "_" + lay + "_pockets_all", 1);
                foreach (var pocket in pocketNames) bag.SetPocket(pocket, false);
                yield return Wait(.6f);

                bag.DiveNow();   // as a tap on the open top starts it (the rim UI goes)
                for (var i = 0; i <= 45; i++)
                {
                    bag.ClockOverride = Mathf.Min(BagStage.RimAt + i / 30f, BagStage.InsideSettled);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    if (seq) Frame(Path.Combine(dir, (n++).ToString("000") + ".jpg"));
                    if (i == 18) Shot(tag + "_" + lay + "_dive", 1);
                }

                yield return new WaitForEndOfFrame();   // ScreenCapture mid-frame grabs the Editor window
                Shot(tag + "_" + lay + "_inside", 1);
                _notes.Add(tag + " " + lay + " labels: " + bag.LabelReport());
                bag.Close();
                for (var i = 0; i <= 57; i++)
                {
                    bag.ClockOverride = Mathf.Max(0f, BagStage.InsideSettled * (1f - i / 57f));
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    if (seq) Frame(Path.Combine(dir, (n++).ToString("000") + ".jpg"));
                    if (i == 30) Shot(tag + "_" + lay + "_close_mid", 1);
                }

                bag.ClockOverride = null;
                yield return Wait(2.2f);
                _notes.Add(tag + " " + lay + ": after CLOSE the bag is " + (menu.Bag == null ? "gone" : "still open"));
            }
        }

        /// <summary>Q9l: the bag sequence under the universe (the shipped menu), as Q4Shots ran it for Q5c.</summary>
        IEnumerator Q9lBag()
        {
            PuzzleMenu.ForceOff = false;
            try
            {
                yield return Q9Step("q9l bag", BagSequence("q9l"));
                Rebuild();
            }
            finally
            {
                PuzzleMenu.ForceOff = true;
                MenuV6Clock.Unfreeze();
            }
        }

        // ------------------------------------------------------------------ Q9m: the customizer

        /// <summary>Q9m: the customizer (AvatarCustomizerUI) over the universe menu, both plans: PROFILE, then CUSTOMIZE in every
        /// category and each of its tabs (a tab that scrolls also scrolled to its bottom), a pending edit's confirm. Each still
        /// gets &lt;name&gt;.fit.json: every live Text with its box and what it needs (an overflow is flagged). Categories and tabs
        /// are found by their controls' names (Cat_* rows, the portrait strip's chips, the right panel's Chip_* tabs), so the
        /// step needs no enum of the customizer. It never presses SAVE (that writes the account).</summary>
        IEnumerator Q9mShots()
        {
            using (UniverseOn.Begin())
            {
                var e = Q9Step("q9m", Q9mBody());
                while (e.MoveNext()) yield return e.Current;
            }

            var av = FindAnyObjectByType<AvatarCustomizerUI>();
            if (av != null) av.HideAll();
            Q9Close();
        }

        static readonly BindingFlags Q9mAny = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        static T Q9mField<T>(object o, string name) where T : class =>
            o == null ? null : o.GetType().GetField(name, Q9mAny)?.GetValue(o) as T;

        IEnumerator Q9mBody()
        {
            foreach (var (w, h, lay) in new[] { (1920, 1080, "land"), (1080, 2340, "port") })
            {
                yield return SetSize(w, h);
                Rebuild();
                yield return Wait(1.6f);
                var av = AvatarCustomizerUI.Ensure();
                yield return null;   // a flipped plan rebuilds the sheets in its Update
                av.OpenProfile();
                yield return Wait(1.4f);   // the entrance and the body's first frames
                yield return new WaitForEndOfFrame();
                Q9mShot(av, "q9m_" + lay + "_profile");
                av.OpenCustomizer();
                yield return Wait(1.4f);
                yield return new WaitForEndOfFrame();
                Q9mShot(av, "q9m_" + lay + "_customize");

                // the categories: the landscape rail's Cat_* rows, or the portrait strip's chips
                var rail = Q9mField<RectTransform>(av, "_railHost");
                var cats = new List<string>();
                if (rail != null)
                {
                    foreach (Transform t in rail)
                        if (t.name.StartsWith("Cat_", StringComparison.Ordinal)) cats.Add(t.name);
                    var strip = rail.Find("Strip/Content");
                    if (cats.Count == 0 && strip != null)
                        foreach (Transform t in strip)
                            if (t.GetComponent<Button>() != null) cats.Add("Strip/Content/" + t.name);
                }

                _notes.Add("q9m " + lay + ": " + cats.Count + " categories");
                var ci = 0;
                foreach (var c in cats)
                {
                    rail = Q9mField<RectTransform>(av, "_railHost");
                    var ct = rail != null ? rail.Find(c) : null;
                    if (ct == null)
                    {
                        _notes.Add("q9m " + lay + ": no " + c);
                        continue;
                    }

                    Click(ct.gameObject);
                    yield return Wait(.7f);
                    yield return new WaitForEndOfFrame();
                    var catTag = (ci++).ToString("00") + "_" + Q9mSafe(c.Substring(c.LastIndexOf('/') + 1).Replace("Cat_", "").Replace("Chip_", ""));
                    Q9mShot(av, "q9m_" + lay + "_cat" + catTag);
                    yield return Q9mScrolled(av, "q9m_" + lay + "_cat" + catTag);

                    // its tabs (the first one is the category's own shot)
                    var right = Q9mField<RectTransform>(av, "_rightHost");
                    var tabs = new List<string>();
                    if (right != null)
                        foreach (Transform t in right)
                            if (t.name.StartsWith("Chip_", StringComparison.Ordinal) && t.GetComponent<Button>() != null) tabs.Add(t.name);
                    for (var k = 1; k < tabs.Count; k++)
                    {
                        right = Q9mField<RectTransform>(av, "_rightHost");
                        var tt = right != null ? right.Find(tabs[k]) : null;
                        if (tt == null) continue;
                        Click(tt.gameObject);
                        yield return Wait(.6f);
                        yield return new WaitForEndOfFrame();
                        var name = "q9m_" + lay + "_cat" + catTag + "_tab" + k.ToString("00") + "_" + Q9mSafe(tabs[k].Replace("Chip_", ""));
                        Q9mShot(av, name);
                        yield return Q9mScrolled(av, name);
                    }
                }

                // a pending edit: RESET (a draft change, nothing saved), then BACK: the leave-without-saving confirm
                var sheet = Q9mField<GameObject>(av, "_customizerSheet");
                var reset = sheet != null ? Q9mFind(sheet.transform, "Reset") : null;
                var back = sheet != null ? Q9mFind(sheet.transform, "Back") : null;
                if (reset != null)
                {
                    Click(reset.gameObject);
                    yield return Wait(.5f);
                    yield return new WaitForEndOfFrame();
                    Q9mShot(av, "q9m_" + lay + "_reset");
                }

                if (back != null)
                {
                    Click(back.gameObject);
                    yield return Wait(.6f);
                    yield return new WaitForEndOfFrame();
                    Q9mShot(av, "q9m_" + lay + "_back");
                }

                av.HideAll();
                yield return Wait(.5f);
            }
        }

        /// <summary>Q9m: the tab's options scrolled to their bottom, when they scroll.</summary>
        IEnumerator Q9mScrolled(AvatarCustomizerUI av, string name)
        {
            var sr = Q9mField<ScrollRect>(av, "_optionScroll");
            if (sr == null || sr.content == null || sr.viewport == null) yield break;
            if (sr.content.rect.height <= sr.viewport.rect.height + 4f) yield break;
            sr.verticalNormalizedPosition = 0f;
            yield return Wait(.25f);
            yield return new WaitForEndOfFrame();
            Q9mShot(av, name + "_end");
            sr.verticalNormalizedPosition = 1f;
        }

        static Transform Q9mFind(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name && t.GetComponent<Button>() != null) return t;
            return null;
        }

        static string Q9mJson(string s) =>
            s.Replace("\\", "/").Replace("\"", "'").Replace("\n", " ").Replace("\r", " ").Replace("\t", " ");

        static string Q9mSafe(string s)
        {
            var sb = new StringBuilder();
            foreach (var ch in s) sb.Append(char.IsLetterOrDigit(ch) ? char.ToLowerInvariant(ch) : '_');
            return sb.ToString();
        }

        /// <summary>Q9m: the still, and every live Text under the customizer with its box and the size its words need there
        /// (wrapped at its width): over = the words leave the box (a one-line Text wider, a wrapped one taller).</summary>
        void Q9mShot(AvatarCustomizerUI av, string name)
        {
            Shot(name, 1);
            Fit(name, false, av.transform);
        }

        /// <summary>
        /// Q9m / Q9n: &lt;name&gt;.fit.json — every live Text under <paramref name="roots"/> with its box and the size its words
        /// need there (wrapped at its width): over = the words leave the box (a one-line Text wider, a wrapped one taller). A
        /// path is relative to its root (prefixed with the root's name when there are several). <paramref name="extended"/>
        /// (Q9n; Q9m's files keep their fields): + "spacing" (its LetterSpacingEffect, counted in needW as the smoke checks
        /// measure: Spacing × characters), "bestFit" / "bestSize" (a best-fit Text is measured at the size best fit drew), and
        /// "digitsInCaption" (digits set in the caption face, Marcellus SC, which draws 1 / 0 as I / O: numbers belong in
        /// figures). Returns the one-line summary ("N texts, k over, d digits in Marcellus").
        /// </summary>
        string Fit(string name, bool extended, params Transform[] roots)
        {
            int n = 0, overN = 0, digitN = 0;
            try
            {
                var sb = new StringBuilder("[\n");
                var first = true;
                var I = CultureInfo.InvariantCulture;
                var multi = roots != null && roots.Length > 1;
                if (roots != null)
                    foreach (var root in roots)
                    {
                        if (root == null) continue;
                        foreach (var t in root.GetComponentsInChildren<Text>(false))
                        {
                            if (t == null || !t.isActiveAndEnabled || string.IsNullOrEmpty(t.text) || t.canvasRenderer.GetInheritedAlpha() < .05f) continue;
                            var r = t.rectTransform.rect;
                            var oneLine = t.horizontalOverflow == HorizontalWrapMode.Overflow;
                            var gs = t.GetGenerationSettings(new Vector2(oneLine ? 0f : r.width, 0f));
                            gs.verticalOverflow = VerticalWrapMode.Overflow;
                            var bestFit = extended && t.resizeTextForBestFit;
                            var bestSize = 0;
                            if (bestFit)
                            {
                                bestSize = FitBestSize(t);
                                gs.resizeTextForBestFit = false;
                                gs.fontSize = bestSize;
                            }

                            var pw = t.cachedTextGeneratorForLayout.GetPreferredWidth(t.text, gs) / t.pixelsPerUnit;
                            var ph = t.cachedTextGeneratorForLayout.GetPreferredHeight(t.text, gs) / t.pixelsPerUnit;
                            // the words as drawn: a rich-text Text's tags (the hall's search mirror: <color=#RRGGBB>) are not
                            // characters on screen, so they neither take spacing nor count as digits
                            var shown = extended ? FitShown(t) : t.text;
                            var spacing = 0f;
                            if (extended && t.TryGetComponent(out LetterSpacingEffect ls) && ls.enabled)
                            {
                                spacing = ls.Spacing;
                                pw += spacing * shown.Length;
                            }

                            var over = (oneLine && pw > r.width + 2f) || ph > r.height + 2f;
                            var digits = extended && t.font != null && t.font.name.IndexOf("Marcellus", StringComparison.OrdinalIgnoreCase) >= 0 &&
                                         FitHasDigit(shown);
                            n++;
                            if (over) overN++;
                            if (digits) digitN++;
                            var wc = new Vector3[4];
                            t.rectTransform.GetWorldCorners(wc);
                            var path = t.name;
                            for (var p = t.transform.parent; p != null && p != root; p = p.parent) path = p.name + "/" + path;
                            if (multi) path = root.name + "/" + path;
                            if (!first) sb.Append(",\n");
                            first = false;
                            sb.Append("{\"path\":\"").Append(path.Replace("\\", "/").Replace("\"", "'")).Append("\",\"text\":\"")
                                .Append(Q9mJson(t.text.Length > 60 ? t.text.Substring(0, 60) : t.text));
                            sb.Append("\",\"w\":").Append(r.width.ToString("0.0", I)).Append(",\"h\":").Append(r.height.ToString("0.0", I))
                                .Append(",\"needW\":").Append(pw.ToString("0.0", I)).Append(",\"needH\":").Append(ph.ToString("0.0", I))
                                .Append(",\"size\":").Append(t.fontSize).Append(",\"font\":\"").Append(t.font != null ? t.font.name : "").Append("\"")
                                .Append(",\"oneLine\":").Append(oneLine ? "true" : "false").Append(",\"over\":").Append(over ? "true" : "false");
                            if (extended)
                                sb.Append(",\"spacing\":").Append(spacing.ToString("0.##", I)).Append(",\"bestFit\":").Append(bestFit ? "true" : "false")
                                    .Append(",\"bestSize\":").Append(bestSize).Append(",\"digitsInCaption\":").Append(digits ? "true" : "false");
                            sb.Append(",\"screen\":[").Append(wc[0].x.ToString("0", I)).Append(',').Append(wc[0].y.ToString("0", I)).Append(',')
                                .Append(wc[2].x.ToString("0", I)).Append(',').Append(wc[2].y.ToString("0", I)).Append("]}");
                        }
                    }

                sb.Append("\n]\n");
                File.WriteAllText(Path.Combine(_out, name + ".fit.json"), sb.ToString());
            }
            catch (Exception ex)
            {
                _notes.Add(name + " fit: " + ex.Message);
                return "fit failed (" + ex.Message + ")";
            }

            return "fit: " + n + " texts, " + overN + " over, " + digitN + " digits in Marcellus";
        }

        /// <summary>Q9n: the size a best-fit Text was drawn at, in its own font units: the generator works in canvas px ×
        /// pixelsPerUnit, so its size is scaled back first; whichever reading lies in the Text's min..max is the one (the min
        /// before it has drawn).</summary>
        static int FitBestSize(Text t)
        {
            int lo = Mathf.Max(1, t.resizeTextMinSize), hi = Mathf.Max(lo, t.resizeTextMaxSize);
            var used = t.cachedTextGenerator.fontSizeUsedForBestFit;
            var scaled = Mathf.RoundToInt(used / Mathf.Max(.0001f, t.pixelsPerUnit));
            if (scaled >= lo && scaled <= hi) return scaled;
            return used >= lo && used <= hi ? used : lo;
        }

        /// <summary>Q9n: a Text's words without its rich-text tags (when it parses them), as the generator draws them.</summary>
        static string FitShown(Text t)
        {
            var s = t.text ?? "";
            return t.supportRichText && s.IndexOf('<') >= 0 ? Regex.Replace(s, "<[^>]*>", "") : s;
        }

        static bool FitHasDigit(string s)
        {
            foreach (var c in s)
                if (c >= '0' && c <= '9') return true;
            return false;
        }

        static bool FindText(Transform root, string text)
        {
            foreach (var t in root.GetComponentsInChildren<Text>(true))
                if (t != null && t.text != null && t.text.ToUpperInvariant().Contains(text)) return true;
            return false;
        }

        // ------------------------------------------------------------------ Q9n: the boot and the deck builder

        const BindingFlags Q9nPriv = BindingFlags.Instance | BindingFlags.NonPublic;

        /// <summary>Q9n: the boot this block built (its host and its BootCanvas): destroyed by reference too, because a step can
        /// leave the canvas inactive, where GameObject.Find no longer sees it.</summary>
        GameObject _q9nHost, _q9nCanvas;

        // BootFlowUI's private Go(Step) / Step / _routine (resolved once, by name: the enum is append-only, never read by int)
        Type _q9nStepT;
        MethodInfo _q9nGo;
        FieldInfo _q9nRoutine;

        /// <summary>Q9n: the account / onboarding steps in the boot's order, each with its still's key (WorldLoad is never built).</summary>
        static readonly (string step, string key)[] Q9nBootSteps =
        {
            ("BootLoad", "bootload"), ("Dob", "dob"), ("AuthChoice", "authchoice"), ("Login", "login"), ("Create", "create"),
            ("Terms", "terms"), ("Prologue", "prologue_t0.8"), ("PickKuriboh", "pickkuriboh"), ("GiftSummary", "giftsummary"),
            ("SpiritMagic", "spiritmagic"), ("TutorialAsk", "tutorialask")
        };

        /// <summary>
        /// Q9n (owner 2026-11-12, "yes": the universe look on the boot title, the account / onboarding cascade and the DECK hall):
        /// at 1920×1080 and 1080×2340, universe on and off (the Stone: the fallback must look as before), a real
        /// <see cref="BootFlowUI"/> built as the boot builds it — the Genesis clip's natural end into the live title, its
        /// settled idle, 4 s of it live, TOUCH TO BEGIN into the menu, the cold open, then every account / onboarding step
        /// through the boot's own Go — and the deck hall with each of its sheets. Every still has .rects.json, .fit.json and a
        /// residue line in the notes (q9n_&lt;lay&gt;_&lt;uni|stone&gt;_*: the same name in both looks is the before / after pair).
        /// On lab_tester only (land.sh's smoke logs it in; this tool switches no account), and nothing that writes the account
        /// is pressed or run: BootLoad's routine is stopped in the frame it starts (it would read the store and route on),
        /// WorldLoad is never built (it persists before its first frame), TOUCH is the handoff without its persistence, no
        /// CONTINUE / I ACCEPT / LOG IN / REGISTER / navi / colour chip is pressed, raycasts are off on the boot canvas, the
        /// hall's sheets open in memory (HallProbe.OpenSheet) and the hall closes through ClearOverlays. A step that throws
        /// is noted and closed; the next starts from a fresh build.
        /// </summary>
        IEnumerator Q9nShots()
        {
            var t0 = Time.realtimeSinceStartup;
            var shots0 = _shots.Count;
            string who = null;
            try
            {
                var acc = WRLDZ.Core.AppSession.Ensure().Account;
                who = acc != null ? acc.username : null;
            }
            catch (Exception ex)
            {
                _notes.Add("q9n: the session could not be read (" + ex.Message + ")");
            }

            if (!string.Equals(who, WRLDZ.Core.AppSession.LabTestUsername, StringComparison.Ordinal))
            {
                _notes.Add("q9n: the session is " + (who == null ? "logged out" : "not " + WRLDZ.Core.AppSession.LabTestUsername) +
                           ": no boot / deck shots (run MenuSmokeTest first; this tool switches no account)");
                yield break;
            }

            foreach (var (w, h, lay) in new[] { (1920, 1080, "land"), (1080, 2340, "port") })
            {
                yield return SetSize(w, h);
                foreach (var uni in new[] { true, false })
                {
                    var pre = "q9n_" + lay + "_" + (uni ? "uni" : "stone") + "_";
                    using (uni ? UniverseOn.Begin() : default)
                    {
                        _notes.Add(pre + "look: CosmosPaint.UniverseOn " + CosmosPaint.UniverseOn);
                        var e = Q9Step(pre + "title", Q9nTitle(pre));
                        while (e.MoveNext()) yield return e.Current;
                        Q9nBootClose();
                        e = Q9Step(pre + "steps", Q9nSteps(pre));
                        while (e.MoveNext()) yield return e.Current;
                        Q9nBootClose();
                        e = Q9Step(pre + "deck", Q9nDeck(pre));
                        while (e.MoveNext()) yield return e.Current;
                        Q9nDeckClose();
                    }
                }
            }

            Q9nResetStatics();
            Rebuild();
            yield return Wait(.4f);
            _notes.Add("q9n: " + (_shots.Count - shots0) + " shots in " +
                       (Time.realtimeSinceStartup - t0).ToString("0", CultureInfo.InvariantCulture) + " s");
        }

        // ---- the boot

        /// <summary>Q9n: a fresh boot as BootFlowBootstrap starts it (play mode: Go(Genesis), the v6 title over the clip and its
        /// read-only session check), the menu torn down first (the boot owns the screen and the one 3D puzzle view), raycasts
        /// off on its canvas.</summary>
        BootFlowUI Q9nBoot()
        {
            Q9nKillBoot();
            ClearMenu();
            MenuV6Clock.Unfreeze();
            _q9nHost = new GameObject("BootFlowHost");
            var boot = _q9nHost.AddComponent<BootFlowUI>();
            try
            {
                boot.BuildAndRun();
            }
            finally
            {
                _q9nCanvas = GameObject.Find("BootCanvas");
                Q9nNoInput();
            }

            return boot;
        }

        /// <summary>Q9n: no TOUCH, TAP TO SKIP, CONTINUE, I ACCEPT … from a stray click in the Game view while the block runs:
        /// every raycaster on the boot canvas and under it (an open dropdown's list and blocker carry their own).</summary>
        void Q9nNoInput()
        {
            var bc = _q9nCanvas != null ? _q9nCanvas : GameObject.Find("BootCanvas");
            if (bc == null) return;
            foreach (var gr in bc.GetComponentsInChildren<GraphicRaycaster>(true))
                if (gr != null) gr.enabled = false;
        }

        /// <summary>Q9n: whatever a boot step left: the boot, its canvas (a kept, DontDestroyOnLoad one too), the sky ascent.</summary>
        void Q9nKillBoot()
        {
            foreach (var go in new[] { _q9nCanvas, _q9nHost })
                if (go != null) DestroyImmediate(go);
            _q9nCanvas = _q9nHost = null;
            foreach (var n in new[] { "BootCanvas", "BootFlowHost", "SkyAscentCanvas" })
                for (var guard = 0; guard < 4; guard++)
                {
                    var g = GameObject.Find(n);
                    if (g == null) break;
                    DestroyImmediate(g);
                }
        }

        /// <summary>Q9n: after a boot block — the boot gone, the one-shot statics back, the menu rebuilt at rest.</summary>
        void Q9nBootClose()
        {
            try { Q9nKillBoot(); }
            catch (Exception ex) { _notes.Add("q9n boot close: " + ex.Message); }
            Q9nResetStatics();
            try { Rebuild(); }
            catch (Exception ex) { _notes.Add("q9n rebuild: " + ex.Message); }
        }

        /// <summary>Q9n: every static the block may set (the clock, the TOUCH loader's disassembly flag, KeepTitle's token).</summary>
        static void Q9nResetStatics()
        {
            MenuV6Clock.Unfreeze();
            DuelDiskMenuUI.DisassembleFromMap = false;
            MenuEntry.SetColdOpen();
        }

        bool Q9nReflect(out string why)
        {
            why = null;
            var t = typeof(BootFlowUI);
            if (_q9nStepT == null) _q9nStepT = t.GetNestedType("Step", BindingFlags.NonPublic);
            if (_q9nStepT == null || !_q9nStepT.IsEnum)
            {
                why = "no private enum BootFlowUI.Step";
                return false;
            }

            if (_q9nGo == null) _q9nGo = t.GetMethod("Go", Q9nPriv, null, new[] { _q9nStepT }, null);
            if (_q9nRoutine == null) _q9nRoutine = t.GetField("_routine", Q9nPriv);
            if (_q9nGo == null) why = "no BootFlowUI.Go(Step)";
            else if (_q9nRoutine == null || _q9nRoutine.FieldType != typeof(Coroutine)) why = "no BootFlowUI._routine (BootLoad could not be stopped)";
            return why == null;
        }

        /// <summary>Q9n: the title's universe flag (TitleStage.Cosmos, read by reflection: P5's title adds it).</summary>
        static bool Q9nTitleCosmos(TitleStage ts, out string state)
        {
            var p = typeof(TitleStage).GetProperty("Cosmos", BindingFlags.Instance | BindingFlags.Public);
            if (ts == null || p == null || p.PropertyType != typeof(bool))
            {
                state = "n/a";
                return false;
            }

            try
            {
                var on = (bool)p.GetValue(ts);
                state = on ? "on" : "off";
                return on;
            }
            catch (Exception ex)
            {
                state = "unreadable (" + ex.Message + ")";
                return false;
            }
        }

        /// <summary>Q9n: one still of a held moment — a frame, its end — with its rects, every word's fit and the residue line
        /// (a real-time recording grabs its stills instead: <see cref="Q9nGrab"/>).</summary>
        IEnumerator Q9nStill(string name, Transform rectRoot, params Transform[] fitRoots)
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            Shot(name, 1);
            Rects(name, rectRoot);
            var fit = Fit(name, true, fitRoots);
            string probe;
            try { probe = Q9Probe(rectRoot); }
            catch (Exception ex) { probe = "probe failed (" + ex.Message + ")"; }
            _notes.Add(name + ": " + probe + "; " + fit);
        }

        void Q9nTry(string label, Action a)
        {
            try { a?.Invoke(); }
            catch (Exception ex)
            {
                _notes.Add(label + ": FAILED (" + ex.GetType().Name + ": " + ex.Message + ")");
            }
        }

        // ---- the title, TOUCH, the cold open

        /// <summary>Q9n: the boot's title from a fresh BootFlowUI — the Genesis handover, the settled idle (raw 24.9: the smoke
        /// check's state; 25.0: P8's), 4 s of it live, TOUCH TO BEGIN into the menu, the cold open.</summary>
        IEnumerator Q9nTitle(string pre)
        {
            var I = CultureInfo.InvariantCulture;
            var boot = Q9nBoot();
            yield return null;
            var bc = _q9nCanvas != null ? _q9nCanvas.transform : null;
            var ts = bc != null ? bc.GetComponentInChildren<TitleStage>(true) : null;
            if (ts == null)
            {
                _notes.Add(pre + "title: no TitleStage under BootCanvas (the legacy cascade ran: " +
                           (TitleStage.WhyNot(MenuAspect.Current) ?? "the v6 title failed to build") + "): no title shots");
                yield break;
            }

            Q9nTitleCosmos(ts, out var cosmos);
            _notes.Add(pre + "title: " + ts.Kind + ", TitleStage.Cosmos " + cosmos +
                       (ts.Missing.Count > 0 ? ", missing " + string.Join(", ", ts.Missing) : ""));
            yield return Q9Step(pre + "genesis", Q9nGenesis(pre, ts));

            // a title without its clip (or with a stalled one) is live within a frame or two; Freeze goes live in any case
            var tw = Time.realtimeSinceStartup;
            while (ts != null && !ts.IsLive && Time.realtimeSinceStartup - tw < 2f) yield return null;
            if (ts == null) yield break;
            yield return Q9Compiled();
            foreach (var raw in new[] { TitleStage.SettledRaw, 25.0 })
            {
                // the universe's sky and cracks run on the menu clock: held at the clock this raw time has, so the frame and
                // its rects are one moment (the Stone title ignores the clock)
                MenuV6Clock.Freeze(Mathf.Max(0f, MenuV6Clock.Now + (float)(raw - ts.Raw)));
                ts.Freeze(raw);
                yield return Q9nStill(pre + "title_raw" + raw.ToString("0.0", I), bc, bc);
                if (ts == null) yield break;
            }

            ts.Unfreeze();
            MenuV6Clock.Unfreeze();
            yield return Q9Step(pre + "title_live", Q9nTitleLive(pre, ts));
            yield return Q9Step(pre + "touch", Q9nTouch(pre, boot, ts));
            yield return Q9Step(pre + "cold", Q9nCold(pre));
        }

        /// <summary>
        /// Q9n: the Genesis clip played to its natural end into the live title, on the boot's own stage (GenesisCut's recipe; a
        /// freeze during the clip would cut without the hold-and-fade): sought to 20.9 s once it shows a frame, frames from raw
        /// 21.2 until 1.5 s after the title went live (&lt;pre&gt;genesis/ + t.csv: wall s since live, raw, live, the held last
        /// frame's alpha, the frame file, the still), stills just before the cut (genesis_pre, from raw 21.45) and .2 / .45 / 1 s
        /// after it. Real time, so the recording must not slow what it records: no frame is recorded just before a still (its
        /// cost would land the still late), and a still is grabbed (screen + rects) and written after the loop
        /// (<see cref="Q9nGrab"/>). Skipped with a note without the local clip (a clone).
        /// </summary>
        IEnumerator Q9nGenesis(string pre, TitleStage ts)
        {
            var I = CultureInfo.InvariantCulture;
            if (TitleStage.GenesisClip(ts.Kind) == null)
            {
                _notes.Add(pre + "genesis: no local clip (MenuV6Local), not shot");
                yield break;
            }

            if (ts.Video == null)
            {
                _notes.Add(pre + "genesis: the title built without its clip (" + (ts.IsLive ? "live at once" : "not live") + "), not shot");
                yield break;
            }

            MenuV6Clock.Unfreeze();
            var t0 = Time.realtimeSinceStartup;
            while (ts != null && ts.Video != null && !ts.IsLive && ts.Video.Raw <= 0 && Time.realtimeSinceStartup - t0 < 8f) yield return null;
            if (ts == null) yield break;
            var vp = ts.Video != null ? ts.Video.GetComponent<UnityEngine.Video.VideoPlayer>() : null;
            if (vp != null && !ts.IsLive) vp.time = 20.9;   // the clip's last .7 s (frame 648 = raw 21.6), not a 21 s wait
            var bc = _q9nCanvas != null ? _q9nCanvas.transform : null;
            var dir = Path.Combine(_out, pre + "genesis");
            Directory.CreateDirectory(dir);
            var csv = new StringBuilder("i,wall_since_live,raw,live,held_alpha,frame,still\n");
            const double preRaw = 21.45;   // the still before the cut (the clip's last frames; live at 21.6)
            var liveMarks = new[] { .2f, .45f, 1f };
            var grabs = new List<Q9nHeld>();
            var liveAt = -1f;
            var before = false;
            int k = 0, n = 0, rows = 0, unrecorded = 0;
            var cost = Q9nFrameCost0;
            t0 = Time.realtimeSinceStartup;
            try
            {
                while (ts != null && Time.realtimeSinceStartup - t0 < 26f)
                {
                    yield return new WaitForEndOfFrame();
                    if (ts == null) break;
                    var now = Time.realtimeSinceStartup;
                    if (ts.IsLive && liveAt < 0) liveAt = now;
                    if (ts.Raw < 21.2 && !ts.IsLive) continue;
                    var held = GameObject.Find("GenesisVideo");
                    var heldImg = held != null ? held.GetComponent<RawImage>() : null;
                    var alpha = heldImg != null ? heldImg.color.a.ToString("0.000", I) : "-";
                    var since = liveAt < 0 ? -1f : now - liveAt;
                    // the same names in both looks (the before / after pair): the moment each was grabbed is in its note
                    string still = null, note = null;
                    if (!before && !ts.IsLive && ts.Raw >= preRaw)
                    {
                        before = true;
                        still = pre + "genesis_pre";
                        note = "raw " + ts.Raw.ToString("0.000", I);
                    }
                    else if (liveAt >= 0f && k < liveMarks.Length && since >= liveMarks[k])
                    {
                        still = pre + "genesis_live+" + liveMarks[k].ToString("0.00", I);
                        note = "live +" + since.ToString("0.000", I) + " s";
                        k++;
                    }

                    // seconds to the next still (raw runs on the clip's own time, ~1 a second)
                    var until = !before && !ts.IsLive ? (float)(preRaw - ts.Raw)
                        : liveAt >= 0f && k < liveMarks.Length ? liveMarks[k] - since
                        : float.PositiveInfinity;
                    var frame = -1;
                    if (still != null)
                    {
                        frame = n++;
                        Q9nGrab(grabs, still, note + ", held frame alpha " + alpha, Path.Combine(dir, "f" + frame.ToString("000") + ".jpg"), bc);
                    }
                    else if (until >= cost + Q9nFrameGap)
                    {
                        frame = n++;
                        var c0 = Time.realtimeSinceStartup;
                        Frame(Path.Combine(dir, "f" + frame.ToString("000") + ".jpg"));
                        cost = Mathf.Lerp(cost, Time.realtimeSinceStartup - c0, .5f);
                    }
                    else unrecorded++;

                    csv.Append(rows++).Append(',').Append(since.ToString("0.000", I)).Append(',').Append(ts.Raw.ToString("0.000", I)).Append(',')
                        .Append(ts.IsLive ? 1 : 0).Append(',').Append(alpha).Append(',').Append(frame).Append(',')
                        .Append(still ?? "").Append('\n');
                    if (since >= 1.5f) break;
                }
            }
            finally
            {
                Q9nWriteHeld(grabs, pre + "title_raw24.9");
            }

            File.WriteAllText(Path.Combine(dir, "t.csv"), csv.ToString());
            _notes.Add(pre + "genesis: " + n + " frames, " + unrecorded + " frames before a still not recorded; a recorded frame cost ~" +
                       (cost * 1000f).ToString("0", I) + " ms (the frames are sampled, not every frame; t.csv has their times)" +
                       (liveAt < 0 ? "; the title never went live in 26 s" : ""));
        }

        /// <summary>Q9n: the live title for 4 s of real time at up to 15 fps (the cracks and the sky in motion):
        /// &lt;pre&gt;title_live/fNNN.jpg + t.csv (s, raw, menu clock).</summary>
        IEnumerator Q9nTitleLive(string pre, TitleStage ts)
        {
            var I = CultureInfo.InvariantCulture;
            var dir = Path.Combine(_out, pre + "title_live");
            Directory.CreateDirectory(dir);
            var csv = new StringBuilder("i,t,raw,clock\n");
            var t0 = Time.realtimeSinceStartup;
            var last = -1f;
            var n = 0;
            while (ts != null && Time.realtimeSinceStartup - t0 < 4f)
            {
                yield return new WaitForEndOfFrame();
                var t = Time.realtimeSinceStartup - t0;
                if (ts == null || (last >= 0f && t - last < 1f / 15f)) continue;
                last = t;
                Frame(Path.Combine(dir, "f" + n.ToString("000") + ".jpg"));
                csv.Append(n).Append(',').Append(t.ToString("0.000", I)).Append(',').Append(ts.Raw.ToString("0.000", I)).Append(',')
                    .Append(MenuV6Clock.Now.ToString("0.000", I)).Append('\n');
                n++;
            }

            File.WriteAllText(Path.Combine(dir, "t.csv"), csv.ToString());
            _notes.Add(pre + "title_live: " + n + " frames over 4 s");
        }

        /// <summary>Q9n: when (s after TOUCH) the handoff's menu loader ran, and how.</summary>
        sealed class Q9nLoad
        {
            public float T0, At = -1f;
            public string How = "";
        }

        /// <summary>
        /// Q9n: TOUCH TO BEGIN for a returning player, without the handoff's persistence (BootFlowUI.HandoffToMenu persists the
        /// account first; nothing here does). A universe title with its own handoff (TitleStage.CosmosHandoff(Action), found by
        /// reflection) gets the boot's loader (<see cref="Q9nLoadMenu"/>) and is recorded in real time; otherwise the D8
        /// handoff: frame-stepped over the kept title canvas as P2 shot it (touch_u*, touch_30fps/), then in real time from a
        /// fresh title (touch_rt*: the same names as the universe's, the before / after pair).
        /// </summary>
        IEnumerator Q9nTouch(string pre, BootFlowUI boot, TitleStage ts)
        {
            if (ts == null)
            {
                _notes.Add(pre + "touch: no title");
                yield break;
            }

            var handoff = typeof(TitleStage).GetMethod("CosmosHandoff", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(Action) }, null);
            var cosmos = Q9nTitleCosmos(ts, out var state);
            if (handoff != null && handoff.ReturnType == typeof(bool) && cosmos)
            {
                if (boot != null) Destroy(boot);   // the boot is done (HandoffToMenu: StopStepCoroutines, _step = Done)
                var load = new Q9nLoad { T0 = Time.realtimeSinceStartup };
                Action loader = () => Q9nLoadMenu(load);
                var handed = false;
                try
                {
                    handed = handoff.Invoke(ts, new object[] { loader }) is bool ok && ok;
                }
                catch (Exception ex)
                {
                    var why = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                    _notes.Add(pre + "touch: CosmosHandoff threw (" + why.GetType().Name + ": " + why.Message + ")");
                }

                if (handed)
                {
                    _notes.Add(pre + "touch: the title's universe handoff (TitleStage.CosmosHandoff)");
                    yield return Q9Step(pre + "touch_rt", Q9nTouchRecord(pre, load));
                    yield break;
                }

                if (load.At >= 0f)
                {
                    _notes.Add(pre + "touch: CosmosHandoff declined after running the loader: no D8 pass");
                    yield break;
                }

                _notes.Add(pre + "touch: CosmosHandoff declined: the D8 handoff");
            }
            else
                _notes.Add(pre + "touch: the D8 handoff (" + (handoff == null || handoff.ReturnType != typeof(bool)
                    ? "no bool TitleStage.CosmosHandoff(Action)" : "TitleStage.Cosmos " + state) + ")");

            yield return Q9Step(pre + "touch_u", Q9nTouchStepped(pre, ts));
            Q9nKillBoot();
            yield return Q9Step(pre + "touch_rt", Q9nTouchD8Live(pre));
        }

        /// <summary>Q9n: the boot's own menu loader for the universe handoff (BootFlowUI.HandoffToMenu's: the map loader's menu
        /// flag minus ReturnToMap — the puzzle waits whole, then flies apart — and AppSession.GoMainMenu, the scene load the
        /// boot runs; MainMenuBootstrap builds the menu with MenuEntry.Take). The scene load is kept, not replaced by an
        /// in-place build: the sky ascent waits for it (SceneManager.sceneLoaded, up to 6 s) and only it removes the boot
        /// canvas, as on the device. Logged out (never on lab_tester) the menu is built in place: the load would go to Boot.</summary>
        void Q9nLoadMenu(Q9nLoad load)
        {
            load.At = Time.realtimeSinceStartup - load.T0;
            var session = WRLDZ.Core.AppSession.Ensure();
            if (session.IsLoggedIn)
            {
                DuelDiskMenuUI.DisassembleFromMap = true;
                load.How = "GoMainMenu";
                session.GoMainMenu();
                return;
            }

            load.How = "in place (logged out)";
            RebuildWith(MenuEntry.Take());
        }

        /// <summary>Q9n: the D8 handoff frame-stepped, P2's recipe over the boot's own canvas: the title left at raw 24.6 and held
        /// at 24.6 + u, its canvas under the menu (sort 49: KeepTitle's canvas part without TitleKeepAlive, which would kill it
        /// between stepped frames) and gone from u 1.5, the menu in its #enter mode at u (touch_u*, touch_30fps/: u 0 → 3.2).</summary>
        IEnumerator Q9nTouchStepped(string pre, TitleStage ts)
        {
            var I = CultureInfo.InvariantCulture;
            var bcGo = _q9nCanvas;
            if (ts == null || bcGo == null)
            {
                _notes.Add(pre + "touch_u: no title");
                yield break;
            }

            var boot = _q9nHost != null ? _q9nHost.GetComponent<BootFlowUI>() : null;
            if (boot != null) Destroy(boot);   // the boot is done (HandoffToMenu: StopStepCoroutines, _step = Done)
            ts.Leave(24.6);
            if (bcGo.TryGetComponent(out Canvas canvas)) canvas.sortingOrder = 49;
            MenuV6Clock.Freeze(0f);   // an entrance built on a clock frozen past its end finishes on its first frame
            var menu = RebuildWith(MenuEntry.Mode.FromTitle);
            var mc = menu != null ? menu.MenuCanvas : null;
            yield return Wait(.6f);
            foreach (var u in new[] { 0f, .3f, .6f, 1f, 1.2f, 1.5f, 1.7f, 1.8f, 1.95f, 2.3f, 2.6f, 2.95f })
            {
                MenuV6Clock.Freeze(u);
                ts.Freeze(24.6 + u);
                bcGo.SetActive(u < TitleKeepAlive.DestroyAtU);
                yield return Q9nStill(pre + "touch_u" + u.ToString("0.00", I), mc,
                    bcGo.activeSelf ? new Transform[] { mc, bcGo.transform } : new Transform[] { mc });
            }

            var seq = Path.Combine(_out, pre + "touch_30fps");
            Directory.CreateDirectory(seq);
            for (var i = 0; i <= 96; i++)
            {
                var u = i / 30f;
                MenuV6Clock.Freeze(u);
                ts.Freeze(24.6 + u);
                bcGo.SetActive(u < TitleKeepAlive.DestroyAtU);
                yield return null;
                yield return new WaitForEndOfFrame();
                Frame(Path.Combine(seq, "f" + i.ToString("000") + ".jpg"));
            }

            MenuV6Clock.Unfreeze();
        }

        /// <summary>Q9n: the D8 handoff in real time from a fresh boot (its title live at the settled idle): HandoffToMenu minus
        /// its persistence — the title leaves, KeepTitle keeps its canvas under the menu, AppSession.GoMainMenu loads the menu
        /// (MainMenuBootstrap takes the FromTitle token) — recorded as the universe handoff is (touch_rt*).</summary>
        IEnumerator Q9nTouchD8Live(string pre)
        {
            var session = WRLDZ.Core.AppSession.Ensure();
            if (!session.IsLoggedIn)
            {
                _notes.Add(pre + "touch_rt: logged out: not shot (GoMainMenu would go to Boot)");
                yield break;
            }

            var boot = Q9nBoot();
            yield return null;
            var bcGo = _q9nCanvas;
            var ts = bcGo != null ? bcGo.GetComponentInChildren<TitleStage>(true) : null;
            if (ts == null)
            {
                _notes.Add(pre + "touch_rt: no title");
                yield break;
            }

            ts.Freeze(TitleStage.SettledRaw);   // live at its settled idle at once (the clip is cut)
            yield return null;
            ts.Unfreeze();
            yield return Wait(.6f);
            if (boot != null) Destroy(boot);
            var load = new Q9nLoad { T0 = Time.realtimeSinceStartup, At = 0f, How = "KeepTitle + GoMainMenu (D8)" };
            ts.Leave();
            MenuEntry.KeepTitle(bcGo, ts);
            session.GoMainMenu();
            yield return Q9Step(pre + "touch_rt", Q9nTouchRecord(pre, load));
        }

        /// <summary>Q9n: TOUCH → menu in real time as the owner sees it (&lt;pre&gt;touch_rt/ + t.csv: s since TOUCH, the frame file,
        /// the scene, the title canvas, the sky ascent and its hold, a menu, the still), stills at .2 / .45 / .7 / 1 / 1.5 / 2 /
        /// 2.6 / 3.4 s (touch_rt*: png + rects), for at least 3.5 s and until the title canvas and the ascent have gone (at most
        /// 9 s), then the menu at rest (touch_end, with the words' fit). The recording must not slow what it records: a recorded
        /// frame costs tens of ms, so none is recorded just before a still (the still lands on its mark), a still is grabbed and
        /// written after the loop (<see cref="Q9nGrab"/>), and none is recorded under the universe ascent's white once the menu
        /// has loaded (all white; the ascent clears it after three frames under 50 ms, which a recorded frame never is).</summary>
        IEnumerator Q9nTouchRecord(string pre, Q9nLoad load)
        {
            var I = CultureInfo.InvariantCulture;
            var dir = Path.Combine(_out, pre + "touch_rt");
            Directory.CreateDirectory(dir);
            var csv = new StringBuilder("i,t,frame,scene,title_canvas,ascent,holding,menu,still\n");
            var marks = new[] { .2f, .45f, .7f, 1f, 1.5f, 2f, 2.6f, 3.4f };
            var grabs = new List<Q9nHeld>();
            int k = 0, n = 0, rows = 0, nearStill = 0, underWhite = 0;
            var ascentSeen = false;
            float t = 0f, quietAt = -1f, cost = Q9nFrameCost0;
            try
            {
                while (true)
                {
                    yield return new WaitForEndOfFrame();
                    t = Time.realtimeSinceStartup - load.T0;
                    var bc = GameObject.Find("BootCanvas");
                    var ascent = SkyAscent.Running;
                    var holding = SkyAscent.Holding;
                    ascentSeen |= ascent;
                    var menu = FindAnyObjectByType<DuelDiskMenuUI>();
                    string still = null;
                    var frame = -1;
                    if (k < marks.Length && t >= marks[k])
                    {
                        still = pre + "touch_rt" + marks[k].ToString("0.00", I);
                        frame = n++;
                        Q9nGrab(grabs, still, "t " + t.ToString("0.000", I) + (ascent && holding && load.At >= 0f ? " (the ascent's white)" : ""),
                            Path.Combine(dir, "f" + frame.ToString("000") + ".jpg"), Q9nTouchRect(menu, bc));
                        k++;
                    }
                    else if (ascent && holding && load.At >= 0f) underWhite++;   // the loader has run: the white covers the screen
                    else if (k < marks.Length && marks[k] - t < cost + Q9nFrameGap) nearStill++;
                    else
                    {
                        frame = n++;
                        var c0 = Time.realtimeSinceStartup;
                        Frame(Path.Combine(dir, "f" + frame.ToString("000") + ".jpg"));
                        cost = Mathf.Lerp(cost, Time.realtimeSinceStartup - c0, .5f);
                    }

                    csv.Append(rows++).Append(',').Append(t.ToString("0.000", I)).Append(',').Append(frame).Append(',')
                        .Append(SceneManager.GetActiveScene().name).Append(',').Append(bc != null ? 1 : 0).Append(',').Append(ascent ? 1 : 0)
                        .Append(',').Append(holding ? 1 : 0).Append(',').Append(menu != null ? 1 : 0).Append(',').Append(still ?? "").Append('\n');
                    if (t >= 3.5f && bc == null && !ascent && quietAt < 0f) quietAt = t;
                    if ((quietAt >= 0f && t >= quietAt + .5f) || t >= 9f) break;
                }
            }
            finally
            {
                Q9nWriteHeld(grabs, pre + "touch_end");
            }

            File.WriteAllText(Path.Combine(dir, "t.csv"), csv.ToString());
            _notes.Add(pre + "touch_rt: " + n + " frames over " + t.ToString("0.0", I) + " s (sampled: a recorded frame cost ~" +
                       (cost * 1000f).ToString("0", I) + " ms; " + nearStill + " frames before a still and " + underWhite +
                       " under the ascent's white not recorded); the loader " +
                       (load.At < 0f ? "never ran" : "ran at " + load.At.ToString("0.00", I) + " s (" + load.How + ")") +
                       "; sky ascent " + (ascentSeen ? "seen" : "not seen") +
                       (quietAt < 0f ? "; the title canvas / the ascent still up at 9 s" : ""));
            var m = FindAnyObjectByType<DuelDiskMenuUI>();
            if (m == null || m.MenuCanvas == null)
            {
                _notes.Add(pre + "touch_end: no menu after the handoff");
                yield break;
            }

            yield return Wait(.4f);
            yield return Q9nStill(pre + "touch_end", m.MenuCanvas, m.MenuCanvas);
        }

        static Transform Q9nTouchRect(DuelDiskMenuUI menu, GameObject title)
        {
            if (menu != null && menu.MenuCanvas != null) return menu.MenuCanvas;
            if (title != null) return title.transform;
            var sky = GameObject.Find("SkyAscentCanvas");
            return sky != null ? sky.transform : null;
        }

        /// <summary>Q9n: a recorded frame's first cost estimate (s; then measured as frames are recorded), and the slack a frame
        /// must leave before the next still for it to be recorded (one Editor frame).</summary>
        const float Q9nFrameCost0 = .1f, Q9nFrameGap = .05f;

        /// <summary>Q9n: a still grabbed inside a real-time recording, written after it.</summary>
        sealed class Q9nHeld
        {
            public string Name, Note, Frame;
            public Texture2D Tex;
        }

        /// <summary>Q9n: one still inside a real-time recording (the caller stands at a frame's end): the screen into memory and
        /// its rects now, the PNG later (<see cref="Q9nWriteHeld"/>): a full-size PNG encode, the words' fit and the residue probe
        /// in the loop would stall the frames after it, landing the next stills late and stretching what runs on frame times.</summary>
        void Q9nGrab(List<Q9nHeld> grabs, string name, string note, string framePath, Transform rectRoot)
        {
            Texture2D tex = null;
            try
            {
                tex = ScreenCapture.CaptureScreenshotAsTexture();
                grabs.Add(new Q9nHeld { Name = name, Note = note, Frame = framePath, Tex = tex });
                tex = null;
                Rects(name, rectRoot);
            }
            catch (Exception ex)
            {
                _notes.Add(name + ": grab failed (" + ex.Message + ")");
            }
            finally
            {
                if (tex != null) Destroy(tex);
            }
        }

        /// <summary>Q9n: the grabbed stills written once their recording is over: the PNG, the recording's frame from the same
        /// screen, the note (the words' fit and residue probe are the at-rest still's, <paramref name="fitAt"/>). Every
        /// texture is released, written or not.</summary>
        void Q9nWriteHeld(List<Q9nHeld> grabs, string fitAt)
        {
            foreach (var g in grabs)
            {
                try
                {
                    if (g.Tex == null) continue;
                    var path = Path.Combine(_out, g.Name + ".png");
                    File.WriteAllBytes(path, g.Tex.EncodeToPNG());
                    _shots.Add(path);
                    if (g.Frame != null) FrameOf(g.Tex, g.Frame);
                    _notes.Add(g.Name + ": " + g.Note + "; real time: png + rects (the words' fit and probe: " + fitAt + ")");
                }
                catch (Exception ex)
                {
                    _notes.Add(g.Name + ": " + ex.Message);
                }
                finally
                {
                    if (g.Tex != null) Destroy(g.Tex);
                    g.Tex = null;
                }
            }

            grabs.Clear();
        }

        /// <summary>Q9n: the cold open (the first-time path's world load lands there: MenuEntry.SetColdOpen + GoMainMenu), on a
        /// frozen clock at .3 / .9 / 1.6 / 2.8 s, once the handoff's title canvas and sky ascent have gone.</summary>
        IEnumerator Q9nCold(string pre)
        {
            var I = CultureInfo.InvariantCulture;
            var tw = Time.realtimeSinceStartup;
            while ((SkyAscent.Running || GameObject.Find("BootCanvas") != null) && Time.realtimeSinceStartup - tw < 6f) yield return null;
            if (SkyAscent.Running || GameObject.Find("BootCanvas") != null)
                _notes.Add(pre + "cold: the handoff's title canvas / sky ascent were still up after 6 s (removed)");
            Q9nKillBoot();
            MenuV6Clock.Freeze(0f);
            var menu = RebuildWith(MenuEntry.Mode.ColdOpen);
            var mc = menu != null ? menu.MenuCanvas : null;
            yield return Wait(.6f);
            foreach (var t in new[] { .3f, .9f, 1.6f, 2.8f })
            {
                MenuV6Clock.Freeze(t);
                yield return Q9nStill(pre + "cold_t" + t.ToString("0.0", I), mc, mc);
            }

            MenuV6Clock.Unfreeze();
        }

        // ---- the account / onboarding steps

        /// <summary>Q9n: every account / onboarding step from one fresh boot, built by the boot's own Go(Step), each shot once its
        /// stagger has landed, with the states worth a still: the DOB month list open, a failed login (its error line and the
        /// fields' flash, visual only), the Prologue's first line and all four. WorldLoad is never built.</summary>
        IEnumerator Q9nSteps(string pre)
        {
            if (!Q9nReflect(out var why))
            {
                _notes.Add(pre + "boot: " + why + ": no step shots");
                yield break;
            }

            var boot = Q9nBoot();
            yield return null;
            foreach (var (step, key) in Q9nBootSteps)
            {
                if (boot == null)
                {
                    _notes.Add(pre + "boot_" + key + ": the boot is gone, the remaining steps not shot");
                    yield break;
                }

                yield return Q9Step(pre + "boot_" + key, Q9nStepShots(pre, boot, step, key));
            }

            _notes.Add(pre + "boot_worldload: not shot (WorldLoad persists the account before its first frame, BootFlowUI.WorldLoadRoutine; " +
                       "its look is a .3 s fade to Void, then the menu's cold open: " + pre + "cold_t*)");
        }

        IEnumerator Q9nStepShots(string pre, BootFlowUI boot, string step, string key)
        {
            var goAt = Time.realtimeSinceStartup;
            if (!Q9nGoStep(pre + "boot_" + key, boot, step)) yield break;
            var bc = _q9nCanvas != null ? _q9nCanvas.transform : null;
            var prologue = step == "Prologue";
            // the outgoing step's .24 s fade, the incoming stagger (.30 s + .035 s a child), the backdrop's crossfade
            yield return Wait(prologue ? .8f : 1.4f);
            if (!prologue) yield return Q9Compiled();
            yield return Q9nBootStill(pre + "boot_" + key, bc);
            if (boot == null) yield break;
            switch (step)
            {
                case "Dob":
                {
                    var dd = Q9mField<Dropdown>(boot, "_dobMonth");
                    if (dd == null)
                    {
                        _notes.Add(pre + "boot_dob_open: no month dropdown (_dobMonth), not shot");
                        break;
                    }

                    dd.Show();   // the list and its blocker only: no value is picked
                    Q9nNoInput();
                    yield return Wait(.5f);
                    yield return Q9nBootStill(pre + "boot_dob_open", bc);
                    if (dd != null) dd.Hide();
                    yield return Wait(.4f);
                    break;
                }
                case "Login":
                {
                    var user = Q9mField<InputField>(boot, "_user");
                    var pass = Q9mField<InputField>(boot, "_pass");
                    var setError = typeof(BootFlowUI).GetMethod("SetError", Q9nPriv, null, new[] { typeof(string) }, null);
                    var flash = typeof(BootFlowUI).GetMethod("FlashFieldError", Q9nPriv, null, new[] { typeof(InputField[]) }, null);
                    if (setError == null || flash == null)
                    {
                        _notes.Add(pre + "boot_login_error: no BootFlowUI.SetError / FlashFieldError, not shot");
                        break;
                    }

                    // OnLogin's failure, its visible half only (TryLogin is never called); the words are the account store's
                    // own for a wrong password (PlayerAccountDatabase.TryLogin)
                    setError.Invoke(boot, new object[] { "Incorrect username or password." });
                    flash.Invoke(boot, new object[] { new[] { user, pass } });
                    yield return Wait(.25f);
                    yield return Q9nBootStill(pre + "boot_login_error", bc);
                    break;
                }
                case "Prologue":
                {
                    // the four lines land on their own (PrologueBeats: 1.4 s, then .55 + 1.05 s a line): nothing is tapped
                    while (boot != null && Time.realtimeSinceStartup - goAt < 6.8f) yield return null;
                    yield return Q9Compiled();
                    yield return Q9nBootStill(pre + "boot_prologue_all", bc);
                    break;
                }
            }
        }

        /// <summary>Q9n: the boot's own Go(step) (private: by reflection, the step by NAME). BootLoad's routine is stopped in this
        /// same frame: after .9 s it reads the store and routes on (an onboarded lab_tester: Persist, then WorldLoad, which
        /// persists again and loads the menu); if it cannot be found the boot is destroyed instead (no BootLoad at all, and the
        /// remaining steps are skipped). False when the step was not built.</summary>
        bool Q9nGoStep(string label, BootFlowUI boot, string step)
        {
            object value;
            try
            {
                value = Enum.Parse(_q9nStepT, step);
            }
            catch (Exception)
            {
                _notes.Add(label + ": no BootFlowUI.Step." + step + ", not shot");
                return false;
            }

            try
            {
                _q9nGo.Invoke(boot, new[] { value });
            }
            finally
            {
                if (step == "BootLoad") Q9nStopBootLoad(label, boot);
                Q9nNoInput();
            }

            return boot != null;
        }

        void Q9nStopBootLoad(string label, BootFlowUI boot)
        {
            if (boot == null) return;
            if (_q9nRoutine.GetValue(boot) is Coroutine co)
            {
                boot.StopCoroutine(co);
                _q9nRoutine.SetValue(boot, null);
                return;
            }

            DestroyImmediate(boot);
            _notes.Add(label + ": BootLoad's routine was not found: the boot was stopped (it would read the store and route on)");
        }

        /// <summary>Q9n: a boot step's still, the menu clock held at its own now for the frame (the universe's sky and cracks read
        /// it; the Stone's steps do not).</summary>
        IEnumerator Q9nBootStill(string name, Transform bc)
        {
            MenuV6Clock.Freeze(MenuV6Clock.Now);
            try
            {
                yield return Q9nStill(name, bc, bc);
            }
            finally
            {
                MenuV6Clock.Unfreeze();
            }
        }

        // ---- the deck hall

        /// <summary>
        /// Q9n: the deck hall opened the menu's own way (OpenHubOverlay(DeckCollection) = OpenDeckHub: through the puzzle on the
        /// universe), its art loaded, held on the hall's clock (FreezeAt; each sheet a few hall seconds after the last, so every
        /// hall-time motion has settled): at rest (1.5 / 6.8), the EXTRA and SIDE tabs (TOME / TRADE are never tapped: they
        /// leave the hall and may save), a search with chips, FILTER, the deck list (the Caret's own tap), ⋯, RENAME, CHOOSE
        /// ICON, a card's tap, the inspect sheet and its +1 flight (drawn only), DRAW 5, DECK INCOMPLETE, MORE OPTIONS'
        /// sub-screen, the box shut as SAVE shuts it and the lid lifting again. Every sheet opens in memory (HallProbe) and
        /// nothing inside it is pressed; CloseSheets puts the hall back after each.
        /// </summary>
        IEnumerator Q9nDeck(string pre)
        {
            var I = CultureInfo.InvariantCulture;
            var open = typeof(DuelDiskMenuUI).GetMethod("OpenHubOverlay", Q9Any, null, new[] { typeof(MenuId) }, null);
            if (open == null)
            {
                _notes.Add(pre + "deck: no DuelDiskMenuUI.OpenHubOverlay(MenuId): no deck shots");
                yield break;
            }

            var menu = Rebuild();
            yield return Wait(2.4f);
            yield return Q9Compiled();
            open.Invoke(menu, new object[] { MenuId.DeckCollection });
            yield return Wait(2.8f);
            var shell = menu != null ? menu.HubShell : null;
            var host = shell != null ? shell.ModalHost : null;
            var hall = host != null ? host.GetComponentInChildren<DeckHall>(true) : null;
            var probe = hall != null ? hall.GetComponent<DeckCollectionScreen.HallProbe>() : null;
            if (hall == null || probe == null)
            {
                _notes.Add(pre + "deck: the DECK route built no hall (" + (DeckHall.WhyNot() ?? "an overlay without a DeckHall") + ")");
                yield break;
            }

            for (var f = 0; f < 90; f++) yield return null;   // the card art loads 4 a frame (DeferredCardArt)
            yield return Q9Compiled();
            _notes.Add(pre + "deck: " + (hall.Stage != null && hall.Stage.Find("Cosmos") != null ? "the universe sky" : "the stone room") +
                       ", MAIN " + probe.MainCount);
            foreach (var at in new[] { 1.5, 6.8 })
            {
                hall.FreezeAt(at);
                yield return Q9nStill(pre + "deck_rest_t" + at.ToString("0.00", I), host, host);
            }

            var t = 6.8;
            foreach (var (tab, key) in new[] { ("Tab_EXTRA", "tab_extra"), ("Tab_SIDE", "tab_side") })
            {
                t += 3;
                yield return Q9nHallStep(pre + "deck_" + key, hall, host, probe, t, () => Q9nPress(hall.transform, tab), .4f, false);
            }

            Q9nTry(pre + "deck Tab_MAIN", () => Q9nPress(hall.transform, "Tab_MAIN"));
            t += 3;
            yield return Q9Step(pre + "deck_search", Q9nHallSearch(pre, hall, host, probe, t));
            // "select" is the Caret's own tap (the hall places and styles the list there); the rest open through HallProbe
            foreach (var (key, which) in new (string key, string which)[]
                         { ("filter", "filter"), ("select", null), ("context", "context"), ("rename", "rename"), ("icons", "icons"), ("card", "card") })
            {
                t += 3;
                Func<bool> opener;
                Func<string> describe = null;
                if (which == null)
                {
                    opener = () => Q9nCaretTap(hall);
                    describe = () => Find(hall.transform, "DeckDropdown") != null ? "DeckDropdown open" : "the Caret opened no DeckDropdown";
                }
                else opener = () => probe.OpenSheet(which);

                if (key == "card") describe = () => "the tap opened " + (probe.LastSheet ?? "nothing");
                yield return Q9nHallStep(pre + "deck_" + key, hall, host, probe, t, opener, key == "card" ? 1f : .7f, true, describe);
            }

            t += 3;
            yield return Q9Step(pre + "deck_inspect", Q9nHallInspect(pre, hall, host, probe, t));
            Q9nTry(pre + "deck_inspect close", probe.CloseSheets);
            yield return Wait(.3f);
            t += 5;
            yield return Q9nHallStep(pre + "deck_draw5", hall, host, probe, t, () => probe.DrawFive(true), .5f, true);
            t += 3;
            yield return Q9nHallStep(pre + "deck_guard", hall, host, probe, t, () => probe.OpenSheet("guard"), .7f, true);
            t += 3;
            yield return Q9nHallStep(pre + "deck_actions", hall, host, probe, t, () => probe.OpenSheet("actions"), 1f, true);
            for (var f = 0; f < 90; f++) yield return null;   // back in the editor: its grids' art again
            t += 3;
            yield return Q9Step(pre + "deck_sealed", Q9nHallSeal(pre, hall, host, probe, t));
            Q9nTry(pre + "deck close", probe.CloseSheets);
        }

        /// <summary>Q9n: one hall sheet (<see cref="Q9nHallSheet"/>, its throw noted), then the hall put back.</summary>
        IEnumerator Q9nHallStep(string name, DeckHall hall, Transform host, DeckCollectionScreen.HallProbe probe, double t,
            Func<bool> open, float settle, bool close, Func<string> describe = null)
        {
            var e = Q9Step(name, Q9nHallSheet(name, hall, host, t, open, settle, describe));
            while (e.MoveNext()) yield return e.Current;
            if (close) Q9nTry(name + " close", probe.CloseSheets);
            yield return Wait(.3f);
        }

        /// <summary>Q9n: opened at hall time <paramref name="t"/>, settled (dims and rises run on real time; a universe popup is
        /// dressed in the frame it is built), then shot 2 hall seconds later (sheets on the hall clock come to rest).</summary>
        IEnumerator Q9nHallSheet(string name, DeckHall hall, Transform host, double t, Func<bool> open, float settle,
            Func<string> describe)
        {
            hall.FreezeAt(t);
            if (!open())
            {
                _notes.Add(name + ": did not open, not shot");
                yield break;
            }

            yield return Wait(settle);
            hall.FreezeAt(t + 2.0);
            if (describe != null) _notes.Add(name + ": " + describe());
            yield return Q9nStill(name, host, host);
        }

        /// <summary>Q9n: a search with chips in memory (HallProbe.SearchPreview: an EXCLUDE word through the field, the MONSTER
        /// chip), its chip pop at .2 and at rest 1.2 hall seconds later; the query and the filter put back.</summary>
        IEnumerator Q9nHallSearch(string pre, DeckHall hall, Transform host, DeckCollectionScreen.HallProbe probe, double t)
        {
            var I = CultureInfo.InvariantCulture;
            hall.FreezeAt(t);
            if (probe.SearchPreview() == null)
            {
                _notes.Add(pre + "deck_search: nothing to search (an empty collection)");
                yield break;
            }

            try
            {
                for (var f = 0; f < 60; f++) yield return null;   // the refilled grid's art
                foreach (var du in new[] { .2, 1.2 })
                {
                    hall.FreezeAt(t + du);
                    yield return Q9nStill(pre + "deck_search_" + du.ToString("0.0", I), host, host);
                }
            }
            finally
            {
                probe.ClearSearch();
            }

            for (var f = 0; f < 60; f++) yield return null;
        }

        /// <summary>Q9n: the inspect sheet on the first collection card at rest, and its +1 flight drawn on its own
        /// (HallProbe.FlyPreview: no TryAdd) at u .4, then landed.</summary>
        IEnumerator Q9nHallInspect(string pre, DeckHall hall, Transform host, DeckCollectionScreen.HallProbe probe, double t)
        {
            hall.FreezeAt(t);
            if (!probe.ShowFirstCard())
            {
                _notes.Add(pre + "deck_inspect: no collection card to inspect");
                yield break;
            }

            hall.FreezeAt(t + 2.0);
            yield return Q9nStill(pre + "deck_inspect", host, host);
            if (!probe.FlyPreview())
            {
                _notes.Add(pre + "deck_plus1_u0.40: no +1 flight (no MAIN slot)");
                yield break;
            }

            hall.FreezeAt(t + 2.4);
            yield return Q9nStill(pre + "deck_plus1_u0.40", host, host);
            hall.FreezeAt(t + 4.0);   // landed (u 1.45)
            yield return null;
        }

        /// <summary>Q9n: the box shut as SAVE shuts it, without saving (HallProbe.Seal), at .32; the lid lifting again (Unseal) at
        /// .25.</summary>
        IEnumerator Q9nHallSeal(string pre, DeckHall hall, Transform host, DeckCollectionScreen.HallProbe probe, double t)
        {
            hall.FreezeAt(t);
            probe.Seal();
            hall.FreezeAt(t + .32);
            yield return Q9nStill(pre + "deck_sealed_0.32", host, host);
            hall.FreezeAt(t + 3.0);
            probe.Unseal();
            hall.FreezeAt(t + 3.25);
            yield return Q9nStill(pre + "deck_lid_0.25", host, host);
            hall.FreezeAt(t + 4.0);
            yield return null;
        }

        /// <summary>Q9n: a hall control's own onClick (the section tabs), when it is live.</summary>
        static bool Q9nPress(Transform root, string name)
        {
            var t = Find(root, name);
            var b = t != null ? t.GetComponent<Button>() : null;
            if (b == null || !b.isActiveAndEnabled || !b.interactable) return false;
            b.onClick.Invoke();
            return true;
        }

        /// <summary>Q9n: the Caret's own tap (its hold handler opens the on-hand deck list; no deck is picked), as P4 taps it.</summary>
        static bool Q9nCaretTap(DeckHall hall)
        {
            var caret = Find(hall.transform, "Caret");
            if (caret == null) return false;
            var es = EventSystem.current != null ? EventSystem.current : FindAnyObjectByType<EventSystem>();
            var ped = new PointerEventData(es) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(caret.gameObject, ped, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(caret.gameObject, ped, ExecuteEvents.pointerUpHandler);
            return true;
        }

        /// <summary>Q9n: after the deck block — every hub sheet closed (ClearOverlays: never the back chip, SAVE or a deck row),
        /// the clock running.</summary>
        void Q9nDeckClose()
        {
            try { Close(FindAnyObjectByType<DuelDiskMenuUI>()); }
            catch (Exception ex) { _notes.Add("q9n deck close: " + ex.Message); }
            MenuV6Clock.Unfreeze();
        }

        IEnumerator Q3Shots()
        {
            PuzzleMenu.ForceOff = false;
            try
            {
                var e = Q3ShotsBody();
                while (e.MoveNext()) yield return e.Current;
            }
            finally
            {
                PuzzleMenu.ForceOff = true;
                MenuV6Clock.Unfreeze();
            }
        }

        static string Lanes(MenuV6Stage stone)
        {
            var sky = stone != null ? stone.Cosmos : null;
            if (sky == null) return "no sky";
            string L(ConstellationField f) => f == null ? "-" : f.Current == null ? "(none)" : f.Current.Key + "#" + f.Cycle;
            return "lanes " + L(sky.Figures) + " / " + L(sky.Figures2);
        }

        static string Labels(Transform root)
        {
            if (root == null) return "";
            var sb = new System.Text.StringBuilder();
            foreach (var l in root.GetComponentsInChildren<PuzzleLabel>(true))
                sb.Append(l.name).Append('=').Append(l.Alpha.ToString("0.00", CultureInfo.InvariantCulture)).Append(' ');
            return sb.ToString().Trim();
        }

        IEnumerator Q3ShotsBody()
        {
            var I = CultureInfo.InvariantCulture;
            foreach (var (w, h, lay) in new[] { (1920, 1080, "land"), (1080, 2340, "port") })
            {
                yield return SetSize(w, h);
                var menu = Rebuild();
                yield return Wait(1.2f);
                var stone = menu != null ? menu.Stone : null;
                var rig = stone != null ? stone.Puzzle : null;
                if (rig == null)
                {
                    _notes.Add("q3 " + lay + ": no puzzle rig (kill switch, or the universe failed: see the Console)");
                    continue;
                }

                var t0 = Time.realtimeSinceStartup;
                while (ShaderUtil.anythingCompiling && Time.realtimeSinceStartup - t0 < 30f) yield return null;
                yield return Wait(.5f);
                var tesla = stone.Tesla;
                var cap = Find(menu.MenuCanvas, "SeasonCap");
                _notes.Add("q3 " + lay + ": tesla " + (tesla != null ? tesla.Branches.Count + " branches, " + tesla.VertexCount + " verts, grow " + tesla.Grow : "NONE") +
                           ", old cracks " + (stone.Cracks == null ? "none" : stone.Cracks.gameObject.activeInHierarchy ? "SHOWN" : "hidden") +
                           ", season caption " + (cap == null ? "none" : cap.gameObject.activeInHierarchy ? "SHOWN" : "hidden") +
                           ", stars+galaxies " + (stone.Cosmos != null && stone.Cosmos.Stars != null ? stone.Cosmos.Stars.Count : 0) +
                           ", aura " + (rig.Auras != null) + ", slots " + rig.Slots.Count);
                foreach (var t in new[] { 2.8, 9.0, 16.0, 30.0 })
                {
                    MenuV6Clock.Freeze((float)t);
                    yield return null;
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Shot("q3_" + lay + "_idle_t" + t.ToString("0.0", I), 1);
                    _notes.Add("q3 " + lay + " t " + t.ToString("0.0", I) + ": " + Lanes(stone) + "; bag " + rig.BagShown.ToString("0.00", I) +
                               "; labels " + Labels(menu.MenuCanvas));
                    if (Math.Abs(t - 9.0) < .01) Rects("q3_" + lay + "_t9.0", menu);
                }

                if (lay == "land")
                {
                    var dirI = Path.Combine(_out, "q3_idle_" + lay);
                    Directory.CreateDirectory(dirI);
                    for (var i = 0; i <= 14 * 15; i++)
                    {
                        MenuV6Clock.Freeze(4f + i / 15f);
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        Frame(Path.Combine(dirI, i.ToString("000") + ".jpg"));
                    }
                }

                // every piece lit in turn (the aura and the shine), at a frozen 10.8 (the shine's band crosses the piece's
                // centre at 1.2 + 2.4 n s)
                foreach (var sl in rig.Slots)
                {
                    sl.HoverTarget = 1f;
                    sl.Hover = 1f;
                    MenuV6Clock.Freeze(10.8f);
                    yield return null;
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Shot("q3_" + lay + "_lit_" + sl.Id, 1);
                    _notes.Add("q3 " + lay + " lit " + sl.Id + ": aura quads " + (rig.Auras != null ? rig.Auras.LitCount : -1));
                    sl.HoverTarget = 0f;
                    sl.Hover = 0f;
                }

                // out (Main -> Away) and back: the flash from the eye, the labels and the bag coming back as it settles
                const float T0 = 40f;
                MenuV6Clock.Freeze(T0);
                yield return null;
                yield return null;
                rig.Transition(null, PuzzleRig.Mode.Away);
                var dir = Path.Combine(_out, "q3_trans_" + lay);
                var seq = lay == "land";
                if (seq) Directory.CreateDirectory(dir);
                var n = 0;
                for (var i = 0; i <= 60; i++)
                {
                    var u = i / 30f;
                    MenuV6Clock.Freeze(T0 + u);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    if (seq) Frame(Path.Combine(dir, (n++).ToString("000") + ".jpg"));
                    if (i == 26 || i == 28 || i == 30)
                    {
                        Shot("q3_" + lay + "_out_f" + i, 1);
                        _notes.Add("q3 " + lay + " out u " + u.ToString("0.000", I) + ": eye flash " + rig.EyeFlash + ", flash " +
                                   rig.FlashAlphaNow.ToString("0.00", I) + " at " + rig.FlashCentre.x.ToString("0", I) + "," +
                                   rig.FlashCentre.y.ToString("0", I) + " (screen " + Screen.width + "x" + Screen.height + ")");
                    }
                }

                var T1 = T0 + 2.0f;
                MenuV6Clock.Freeze(T1);
                yield return null;
                MenuV6Clock.Freeze(T1 + .2f);
                yield return null;
                var back0 = T1 + .2f;
                for (var i = 0; i <= 60; i++)
                {
                    var u = i / 30f;
                    MenuV6Clock.Freeze(back0 + u);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    if (seq) Frame(Path.Combine(dir, (n++).ToString("000") + ".jpg"));
                    if (i == 28 || i == 45 || i == 51 || i == 54 || i == 57 || i == 60)
                    {
                        if (i == 28 || i == 54) Shot("q3_" + lay + "_back_f" + i, 1);
                        _notes.Add("q3 " + lay + " back u " + u.ToString("0.000", I) + ": bag " + rig.BagShown.ToString("0.00", I) +
                                   ", labels " + Labels(menu.MenuCanvas) + (i == 28 ? ", eye flash " + rig.EyeFlash + " at " +
                                   rig.FlashCentre.x.ToString("0", I) + "," + rig.FlashCentre.y.ToString("0", I) : ""));
                    }
                }

                _notes.Add("q3 " + lay + ": after the way back the rig is " + rig.Current + (rig.Busy ? " (busy)" : ""));
                MenuV6Clock.Unfreeze();
            }
        }

        IEnumerator Q1Shots()
        {
            PuzzleMenu.ForceOff = false;
            try
            {
                var e = Q1ShotsBody();
                while (e.MoveNext()) yield return e.Current;
            }
            finally
            {
                PuzzleMenu.ForceOff = true;
                MenuV6Clock.Unfreeze();
            }
        }

        IEnumerator Q1ShotsBody()
        {
            var I = CultureInfo.InvariantCulture;
            foreach (var (w, h, lay) in new[] { (1920, 1080, "land"), (1080, 2340, "port") })
            {
                yield return SetSize(w, h);
                var menu = Rebuild();
                yield return Wait(1.2f);
                var stone = menu != null ? menu.Stone : null;
                var rig = stone != null ? stone.Puzzle : null;
                if (rig == null)
                {
                    _notes.Add("q1 " + lay + ": no puzzle rig (kill switch, or the universe failed: see the Console)");
                    continue;
                }

                var t0 = Time.realtimeSinceStartup;
                while (ShaderUtil.anythingCompiling && Time.realtimeSinceStartup - t0 < 30f) yield return null;
                yield return Wait(.5f);
                _notes.Add("q1 " + lay + ": pieces " + rig.PieceCount + (rig.OwnerModel ? " (the owner's model)" : " (fallback)") +
                           ", slots " + rig.Slots.Count + ", texture " +
                           (rig.Texture != null ? rig.Texture.width + "x" + rig.Texture.height : "none") + ", sky " +
                           (stone.Cosmos != null) + ", figures " + (stone.Cosmos != null && stone.Cosmos.Figures != null) +
                           ", stars " + (stone.Cosmos != null && stone.Cosmos.Stars != null ? stone.Cosmos.Stars.Count : 0) +
                           ", hidden " + stone.CosmosHidden.Count);
                foreach (var t in new[] { 2.8, 4.0, 6.0, 9.0, 20.0, 38.0, 54.0, 70.0, 86.0 })
                {
                    MenuV6Clock.Freeze((float)t);
                    yield return null;
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Shot("q1_" + lay + "_idle_t" + t.ToString("0.0", I), 1);
                }

                var deck = rig.Slots.Find(x => x.Id == "deck");
                if (deck != null)
                {
                    deck.HoverTarget = 1f;
                    deck.Hover = 1f;
                    MenuV6Clock.Freeze(6f);
                    yield return null;
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Shot("q1_" + lay + "_hover_deck", 1);
                    deck.HoverTarget = 0f;
                    deck.Hover = 0f;
                }

                // out (Main -> Away, nothing opens at the flash) and back (the rig sees nothing over it and returns)
                const float T0 = 30f;
                MenuV6Clock.Freeze(T0);
                yield return null;
                rig.Transition(null, PuzzleRig.Mode.Away);
                var dir = Path.Combine(_out, "q1_trans_" + lay);
                var seq = lay == "land";
                if (seq) Directory.CreateDirectory(dir);
                var keys = new[] { .4f, .8f, .94f, 1.2f, 1.6f };
                var n = 0;
                for (var i = 0; i <= 60; i++)
                {
                    var u = i / 30f;
                    MenuV6Clock.Freeze(T0 + u);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    if (seq) Frame(Path.Combine(dir, (n++).ToString("000") + ".jpg"));
                    foreach (var k in keys)
                        if (Mathf.Abs(u - k) < .017f)
                            Shot("q1_" + lay + "_out_u" + k.ToString("0.00", I), 1);
                }

                _notes.Add("q1 " + lay + ": after the out transition the rig is " + rig.Current + (rig.Busy ? " (busy)" : ""));
                var T1 = T0 + 2.0f;
                MenuV6Clock.Freeze(T1);
                yield return null;
                MenuV6Clock.Freeze(T1 + .2f);   // the rig sees nothing over it for > 0.12 s: back to the menu
                yield return null;
                var back0 = T1 + .2f;
                for (var i = 0; i <= 60; i++)
                {
                    var u = i / 30f;
                    MenuV6Clock.Freeze(back0 + u);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    if (seq) Frame(Path.Combine(dir, (n++).ToString("000") + ".jpg"));
                    foreach (var k in keys)
                        if (Mathf.Abs(u - k) < .017f)
                            Shot("q1_" + lay + "_back_u" + k.ToString("0.00", I), 1);
                }

                _notes.Add("q1 " + lay + ": after the way back the rig is " + rig.Current + (rig.Busy ? " (busy)" : ""));

                // DUEL through the puzzle: the choice opens at the flash; STAY closes it and the pieces come back
                MenuV6Clock.Unfreeze();
                var hero = Find(menu.MenuCanvas, "Dest_STORY");   // Q6a: DUEL (the centre door is WORLD MAP)
                if (hero != null)
                {
                    Click(hero.gameObject);
                    yield return Wait(.5f);
                    Shot("q1_" + lay + "_duel_assembling", 1);
                    yield return Wait(2.6f);
                    Shot("q1_" + lay + "_duelchoice", 1);
                    var stay = Find(menu.MenuCanvas, "Stay");
                    _notes.Add("q1 " + lay + ": DUEL -> " + (Find(menu.MenuCanvas, "Popover_DuelChoice") != null ? "Popover_DuelChoice" : "no popover") +
                               ", rig " + rig.Current);
                    if (stay != null)
                    {
                        Click(stay.gameObject);
                        yield return Wait(3.2f);
                        Shot("q1_" + lay + "_duel_back", 1);
                        _notes.Add("q1 " + lay + ": STAY -> rig " + rig.Current + (rig.Busy ? " (busy)" : ""));
                    }
                }

                MenuV6Clock.Unfreeze();
            }
        }

        IEnumerator P7Shots()
        {
            var I = CultureInfo.InvariantCulture;
            foreach (var (w, h, lay) in new[] { (1920, 1080, "land"), (1080, 2340, "port") })
            {
                yield return SetSize(w, h);
                var kind = w >= h ? MenuLayoutKind.Landscape : MenuLayoutKind.Portrait;
                var menu = Rebuild();
                yield return Wait(.8f);
                var stone = menu != null ? menu.Stone : null;
                if (stone != null && stone.Dread != null)
                {
                    var nl = stone.NameLabel;
                    _notes.Add("p7 " + lay + ": name column " + stone.NameColumn + ", sky-lid rect " + stone.Dread.D.SkyRect +
                               (nl != null ? ", name '" + nl.text + "' at " + nl.fontSize + " px" : ""));
                    stone.Dread.PlayStory(0);
                    foreach (var t in new[] { 12.8, 13.6, 14.3 })
                    {
                        MenuV6Clock.Freeze((float)t);
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        Shot("p7_" + lay + "_story_t" + t.ToString("0.000", I), 1);
                    }

                    stone.Dread.StopStory();
                    MenuV6Clock.Unfreeze();
                }
                else _notes.Add("p7 " + lay + ": no dread ladder (no story shots)");

                ClearMenu();
                RectTransform tc = null;
                TitleStage ts = null;
                try
                {
                    tc = WrldzTheme.Canvas("TitleCaptureCanvas", 49, aspect: true);
                    ts = TitleStage.Build(tc, kind, new TitleStage.Options { Video = false, StartRaw = TitleStage.GenEndRaw });
                }
                catch (Exception ex)
                {
                    _notes.Add("p7 " + lay + " title: " + ex.Message);
                }

                if (ts != null)
                {
                    if (ts.Fog == null) _notes.Add("p7 " + lay + " title: no live fog");
                    foreach (var pass in new[] { "fresh", "held", "compiled" })
                    {
                        if (pass == "compiled" && ts.Fog != null)
                        {
                            var t0 = Time.realtimeSinceStartup;
                            while ((ShaderUtil.anythingCompiling || !Variants(out _)) && Time.realtimeSinceStartup - t0 < 10f) yield return null;
                            if (!Variants(out var st)) _notes.Add("p7 " + lay + " title: the variants are not compiled after 10 s (" + st + ")");
                        }

                        // held: every cel quad is held back as while its variant compiles (reset below and in Finish)
                        CelSmokeVariants.ForceNotReady = pass == "held";
                        try
                        {
                            foreach (var raw in new[] { 24.9, 25.0 })
                            {
                                ts.Freeze(raw);
                                yield return null;
                                yield return new WaitForEndOfFrame();
                                var name = "p7_" + lay + "_title_" + pass + "_raw" + raw.ToString("0.0", I);
                                var cyan = ShotCyan(name);
                                var g = ts.Fog != null ? ts.Fog.Graphic : null;
                                _notes.Add(name + ": cyan px " + cyan + (g != null ? ", fog held " + g.Held + " drawn " + g.Drawn + " crop " + g.Crop : "") +
                                           ", variants " + VariantStates() + (pass == "held" ? " (expect: cyan px 0, held True, drawn zero)" : ""));
                            }
                        }
                        finally
                        {
                            CelSmokeVariants.ForceNotReady = false;
                        }
                    }
                }

                if (tc != null) Destroy(tc.gameObject);
                yield return null;
                Rebuild();
                yield return Wait(.4f);
            }
        }

        /// <summary>
        /// P8 (PERF_PLAN.md step 0 + the A/B rule: the draw-call work must not change a pixel), for 1920×1080 and 1080×2340 and
        /// four modes in this one session — off (P7's draws: no deck art atlas, RigShapes on UGUI's white, every packed sprite
        /// drawn from its own texture), atlas (the Sprite Atlas V2 pages alone), deckart (the deck's run-time art pages alone)
        /// and on (the shipped state) — the same frozen frames: the menu at rest (2.8), in the first omen (19.268) and at the
        /// story's sky-lid (13.6), the title at its idle (raw 25) and the deck hall at rest (6.8, its art loaded). Each frame: a
        /// still p8_&lt;layout&gt;_&lt;frame&gt;_&lt;mode&gt;.png, the Profiler's counters over 12 frames, the Game view's statistics,
        /// MenuV6Budget's counts and the draw-order audit; off and on also the Frame Debugger's list of every draw with its
        /// texture, shader and batch-break cause (<see cref="MenuV6FrameDebug"/>; ≤ 50 s a frame, ≤ 720 s a session). The
        /// switches go back on whatever happens. budget_p8.json. P9 / P9e (phase p9*): the same session as &lt;phase&gt;_*.png /
        /// budget_&lt;phase&gt;.json, the deck hall's inspect sheet (8.8) and +1 flight (u .2 / .4 / .6 / .9) and, at fixed hall
        /// times, the search, the deck select, the sealed box and the lid lifting again (<see cref="P9HallFrames"/>; their P4
        /// stills vary from session to session), every frame in three modes: off, atlas and on (P9e: the deck's two Sprite Atlas
        /// groups are retired, so on the deck "atlas" is the six remaining groups' share and on vs atlas is the card-art pages'
        /// share). Each deck frame also records what its Images draw from (the packed sprites by atlas page: none may sit on a
        /// retired page), and the budget records whether the retired groups are gone.
        /// </summary>
        IEnumerator P8Session()
        {
            var I = CultureInfo.InvariantCulture;
            // P9 / P9e: the same session under its own names (p9e_*.png, budget_p9e.json) plus the deck's inspect sheet, +1 flight
            // and hall frames
            var pre = string.IsNullOrEmpty(_phase) ? "p8" : _phase.StartsWith("p9e") ? "p9e" : _phase.StartsWith("p9") ? "p9" : "p8";
            var inspect = pre != "p8";
            var fdOk = MenuV6FrameDebug.Available(out var fdWhy);
            var fdLeft = 720.0;   // the Frame Debugger's share of the 1500 s watchdog (20 frames, 50 s each at most)
            var sb = new StringBuilder("{\n  \"phase\": ").Append(Q(_phase)).Append(", \"unity\": ").Append(Q(Application.unityVersion));
            sb.Append(",\n  \"frameDebugger\": ").Append(Q(fdOk ? "available" : "unavailable: " + fdWhy));
            sb.Append(",\n  \"atlases\": ").Append(Q(MenuV6Perf.AtlasLine()));
            sb.Append(",\n  \"deckArtSupported\": ").Append(DeckArtAtlas.Supported ? "true" : "false");
            sb.Append(",\n  \"retired\": ").Append(Q(RetiredLine()));
            // (mode, deckArt, shapes, bypass, fd): P8 off / atlas / deckart / on; P9 / P9e off / atlas / on (the deck art share is
            // on vs atlas)
            var modes = new List<(string, bool, bool, bool, bool)> { ("off", false, false, true, true), ("atlas", false, false, false, false) };
            if (!inspect) modes.Add(("deckart", true, false, true, false));
            modes.Add(("on", true, true, false, true));
            foreach (var (w, h, lay) in new[] { (1920, 1080, "land"), (1080, 2340, "port") })
            {
                yield return SetSize(w, h);
                var kind = w >= h ? MenuLayoutKind.Landscape : MenuLayoutKind.Portrait;
                sb.Append(",\n  ").Append(Q(lay)).Append(": {");
                var firstMode = true;
                foreach (var (mode, deckArt, shapes, bypass, fd) in modes)
                {
                    MenuV6Perf.DeckArtAtlas = deckArt;
                    MenuV6Perf.ShapesOnAtlas = shapes;
                    MenuV6Perf.AtlasBypass = bypass;
                    sb.Append(firstMode ? "" : ",").Append("\n    ").Append(Q(mode)).Append(": {\"switches\": ").Append(Q(MenuV6Perf.State()));
                    firstMode = false;
                    var useFd = fd && fdOk;
                    try
                    {
                        // 1. the menu (the deck art switch alone changes nothing there: not shot in that mode)
                        if (mode != "deckart")
                        {
                            var menu = Rebuild();
                            yield return Wait(.8f);
                            var stone = menu != null ? menu.Stone : null;
                            if (stone == null) _notes.Add(pre + " " + lay + " " + mode + ": the legacy menu built");
                            else
                                foreach (var (frame, t, story) in new[] { ("menu_rest", 2.8, false), ("menu_omen", 19.268, false), ("menu_skylid", 13.6, true) })
                                {
                                    if (story && stone.Dread == null) continue;
                                    if (story) stone.Dread.PlayStory(0);
                                    MenuV6Clock.Freeze((float)t);
                                    var job = new P8Job();
                                    yield return P8Frame(pre + "_" + lay + "_" + frame + "_" + mode, frame, stone.Root, stone, useFd && fdLeft > 0, sb, job);
                                    fdLeft -= job.FdSeconds;
                                    if (story) stone.Dread.StopStory();
                                    MenuV6Clock.Unfreeze();
                                }

                            // 2. the title at its idle (the menu torn down first: its opaque canvas sorts above the title's 49)
                            ClearMenu();
                            RectTransform tc = null;
                            TitleStage ts = null;
                            try
                            {
                                tc = WrldzTheme.Canvas("TitleCaptureCanvas", 49, aspect: true);
                                ts = TitleStage.Build(tc, kind, new TitleStage.Options { Video = false, StartRaw = TitleStage.GenEndRaw });
                            }
                            catch (Exception ex)
                            {
                                _notes.Add(pre + " " + lay + " " + mode + " title: " + ex.Message);
                            }

                            if (ts != null)
                            {
                                ts.Freeze(25.0);
                                yield return null;
                                var job = new P8Job();
                                yield return P8Frame(pre + "_" + lay + "_title_idle_" + mode, "title_idle", ts.Root, null, useFd && fdLeft > 0, sb, job);
                                fdLeft -= job.FdSeconds;
                            }

                            if (tc != null) Destroy(tc.gameObject);
                            yield return null;
                        }

                        // 3. the deck hall at rest, its art loaded (DeferredCardArt: 4 a frame) and, with deckart, on its pages
                        {
                            var menu = Rebuild();
                            yield return Wait(.6f);
                            var dest = Find(menu.MenuCanvas, "Dest_DECK");
                            if (dest != null)
                            {
                                Click(dest.gameObject);
                                yield return null;
                                var deckCta = Find(menu.MenuCanvas, "Cta");
                                var deckCtaBtn = deckCta != null ? deckCta.GetComponent<Button>() : null;
                                if (deckCtaBtn != null) deckCtaBtn.onClick.Invoke();
                            }

                            yield return Wait(.6f);
                            var shell = menu.HubShell;
                            var hall = shell != null && shell.ModalHost != null ? shell.ModalHost.GetComponentInChildren<DeckHall>(true) : null;
                            if (hall == null) _notes.Add(pre + " " + lay + " " + mode + ": no deck hall (" + DeckHall.WhyNot() + ")");
                            else
                            {
                                yield return Wait(1.6f);
                                hall.FreezeAt(6.8);
                                var job = new P8Job();
                                yield return P8Frame(pre + "_" + lay + "_deck_rest_" + mode, "deck_rest", hall.transform, null, useFd && fdLeft > 0, sb, job);
                                fdLeft -= job.FdSeconds;
                                // P9: the inspect sheet on the first collection card and the +1 flight from it (P8's see-through
                                // plate showed only there: its A/B never opened them), at fixed hall times — the clock stays
                                // frozen: the sheet snaps open at 6.8 and is shot at 8.8, the flight starts at 8.8 (u .2-.9)
                                if (inspect)
                                {
                                    hall.TryGetComponent(out DeckCollectionScreen.HallProbe probe);
                                    if (probe == null || !probe.ShowFirstCard()) _notes.Add(pre + " " + lay + " " + mode + ": no collection card to inspect");
                                    else
                                    {
                                        hall.FreezeAt(8.8);
                                        yield return P8Frame(pre + "_" + lay + "_deck_inspect_" + mode, "deck_inspect", hall.transform, null, false, sb, new P8Job());
                                        if (probe.FlyPreview())
                                            foreach (var du in new[] { .2, .4, .6, .9 })
                                            {
                                                var key = "deck_plus1_u" + du.ToString("0.00", I);
                                                hall.FreezeAt(8.8 + du);
                                                yield return P8Frame(pre + "_" + lay + "_" + key + "_" + mode, key, hall.transform, null, false, sb, new P8Job());
                                            }
                                        else _notes.Add(pre + " " + lay + " " + mode + ": no +1 flight (no MAIN slot)");
                                        // P9 (attempt 4): the flight lands and the sheet folds on the frozen clock too, so every
                                        // frame after them is at the same hall time in every mode (the flight is done at u 1.45,
                                        // the sheet is gone 1.45 s after its close)
                                        hall.FreezeAt(11.0);
                                        yield return Wait(.3f);
                                        probe.HideCard();
                                        hall.FreezeAt(13.0);
                                        yield return Wait(.3f);
                                    }

                                    // P9 (attempt 4): the search / deck select / sealed / lid frames, at fixed hall times
                                    if (probe != null) yield return P9HallFrames(pre, lay, mode, hall, probe, sb);
                                }

                                MenuV6Clock.Unfreeze();
                            }

                            if (shell != null) shell.ClearOverlays();
                            yield return null;
                        }
                    }
                    finally
                    {
                        MenuV6Perf.SetAll(true);
                        MenuV6Clock.Unfreeze();
                    }

                    sb.Append('}');
                }

                sb.Append('}');
            }

            sb.Append(",\n  \"frameDebuggerSecondsLeft\": ").Append(fdLeft.ToString("0", I)).Append("\n}\n");
            try { File.WriteAllText(Path.Combine(_out, "budget_" + pre + ".json"), sb.ToString()); }
            catch (Exception ex) { _notes.Add("budget_" + pre + ".json: " + ex.Message); }
            Rebuild();
            yield return Wait(.4f);
        }

        /// <summary>
        /// P9 (attempt 4): the deck frames whose P4 stills (P4Shots) are shot at hall times that depend on the session's pace —
        /// the search, the deck select, the box shut (sealed) and the lid lifting again all start at hall.Now after real-time
        /// waits, so the crack band, the motes and the Scale's glow (pure functions of the hall time) differ from session to
        /// session (attempts 2 and 3, same code and atlas files: 366-1,605 px &gt; 2 on these stills, 0 on every other one) —
        /// here at FIXED hall times on a frozen clock, in every mode of the A/B session, so each one is judged against this
        /// session's own off twin: &lt;phase&gt;_&lt;layout&gt;_deck_{search_0.2, search_1.2, select, sealed_0.20 / 0.32 / 1.77,
        /// lid_0.10 / 0.25 / 0.50}_&lt;mode&gt;.png. The same steps and offsets as P4Shots, in memory (nothing is saved; the box is
        /// shut visually only; no deck is picked); the real-time waits run with the clock frozen (the card art loads 4 a frame,
        /// the deck list's rows rise on unscaled time). DRAW 5 (random) is not shot.
        /// </summary>
        IEnumerator P9HallFrames(string pre, string lay, string mode, DeckHall hall, DeckCollectionScreen.HallProbe probe, StringBuilder sb)
        {
            var I = CultureInfo.InvariantCulture;
            // the search with chips (the EXCLUDE word through the field, the MONSTER chip) at 13.0: the chip pop at .2, at rest 1.2
            const double tq = 13.0;
            hall.FreezeAt(tq);
            if (probe.SearchPreview() != null)
            {
                // the refilled grids' card art loads on the frozen clock (DeferredCardArt: 4 a frame for the whole screen, ~130
                // chips): 90 frames, so every mode shoots it complete
                for (var f = 0; f < 90; f++) yield return null;
                foreach (var du in new[] { .2, 1.2 })
                {
                    var key = "deck_search_" + du.ToString("0.0", I);
                    hall.FreezeAt(tq + du);
                    yield return P8Frame(pre + "_" + lay + "_" + key + "_" + mode, key, hall.transform, null, false, sb, new P8Job());
                }

                probe.ClearSearch();
                for (var f = 0; f < 90; f++) yield return null;
            }
            else _notes.Add(pre + " " + lay + " " + mode + ": nothing to search (empty collection)");

            // the deck select at 15.0: the Caret's own tap opens the on-hand deck list (no deck is picked), shot .5 s later
            const double tc = 15.0;
            hall.FreezeAt(tc);
            var caret = Find(hall.transform, "Caret");
            if (caret != null)
            {
                var ped = new PointerEventData(EventSystem.current);
                ExecuteEvents.Execute(caret.gameObject, ped, ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(caret.gameObject, ped, ExecuteEvents.pointerUpHandler);
                yield return Wait(.6f);   // the rows rise on unscaled time (0.22 s each, 0.045 s apart)
                hall.FreezeAt(tc + .5);
                yield return P8Frame(pre + "_" + lay + "_deck_select_" + mode, "deck_select", hall.transform, null, false, sb, new P8Job());
                if (Find(hall.transform, "DeckDropdown") == null) _notes.Add(pre + " " + lay + " " + mode + ": the Caret opened no DeckDropdown");
                ped = new PointerEventData(EventSystem.current);
                ExecuteEvents.Execute(caret.gameObject, ped, ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(caret.gameObject, ped, ExecuteEvents.pointerUpHandler);
                yield return Wait(.4f);
            }
            else _notes.Add(pre + " " + lay + " " + mode + ": no Caret");

            // the box shut as SAVE shuts it at 18.0 (.2 / .32 / 1.77), then the lid lifting again at 20.0 (.1 / .25 / .5)
            const double ts = 18.0, tl = 20.0;
            hall.FreezeAt(ts);
            probe.Seal();
            foreach (var dt in new[] { .2, .32, 1.77 })
            {
                var key = "deck_sealed_" + dt.ToString("0.00", I);
                hall.FreezeAt(ts + dt);
                yield return P8Frame(pre + "_" + lay + "_" + key + "_" + mode, key, hall.transform, null, false, sb, new P8Job());
            }

            hall.FreezeAt(tl);
            probe.Unseal();
            foreach (var dv in new[] { .1, .25, .5 })
            {
                var key = "deck_lid_" + dv.ToString("0.00", I);
                hall.FreezeAt(tl + dv);
                yield return P8Frame(pre + "_" + lay + "_" + key + "_" + mode, key, hall.transform, null, false, sb, new P8Job());
            }
        }

        sealed class P8Job
        {
            public double FdSeconds;
        }

        /// <summary>P8: one frozen frame — its still, then the counters, and the Frame Debugger's list when asked. JSON member
        /// <paramref name="key"/> of the mode's object.</summary>
        IEnumerator P8Frame(string shot, string key, Transform root, MenuV6Stage stone, bool fd, StringBuilder sb, P8Job job)
        {
            var I = CultureInfo.InvariantCulture;
            yield return null;
            yield return null;
            yield return new WaitForEndOfFrame();
            Shot(shot, 1);
            var recs = StartRenderRecorders(out var names);
            for (var f = 0; f < 12; f++) yield return null;
            var counts = MenuV6Budget.Measure(root, stone);
            sb.Append(", ").Append(Q(key)).Append(": {\"shot\": ").Append(Q(shot + ".png"));
            for (var i = 0; i < names.Count; i++)
            {
                var v = recs[i].Valid ? recs[i].LastValue.ToString(I) : "null";
                // only the counters this budget reads (P6's file held ~200 zero recorders)
                if (names[i].EndsWith(" Count", StringComparison.Ordinal) || names[i] == "Material.SetPassFast" || names[i].StartsWith("UGUI.", StringComparison.Ordinal) ||
                    names[i].StartsWith("Canvas.", StringComparison.Ordinal))
                    sb.Append(", ").Append(Q(names[i])).Append(": ").Append(v);
                recs[i].Dispose();
            }

            sb.Append(", \"unityStats\": ").Append(EditorStats()).Append(", \"counts\": ").Append(MenuV6Budget.Json(counts));
            sb.Append(", \"audit\": ").Append(BatchAudit(root));
            // the P8 switches' reach in this frame: shape layers on an atlas page, card art on the deck pages
            var shapes = 0;
            var onPage = 0;
            if (root != null)
                foreach (var g in root.GetComponentsInChildren<RigShapes>(false))
                {
                    if (g == null || !g.isActiveAndEnabled) continue;
                    shapes++;
                    if (g.Page != null) onPage++;
                }

            var arts = 0;
            var atlased = 0;
            var deck = key.StartsWith("deck_", StringComparison.Ordinal);
            if (root != null && deck)
                foreach (var img in root.GetComponentsInChildren<Image>(false))
                {
                    if (img == null || img.name != "A" || img.sprite == null) continue;
                    arts++;
                    if (DeckArtAtlas.IsAtlased(img.sprite)) atlased++;
                }

            sb.Append(", \"p8\": {\"rigShapes\": ").Append(shapes).Append(", \"rigShapesOnPage\": ").Append(onPage)
                .Append(", \"chipArt\": ").Append(arts).Append(", \"chipArtOnPages\": ").Append(atlased)
                .Append(", \"deckAtlas\": ").Append(Q(DeckArtAtlas.Line())).Append('}');
            // P9e: what the deck's Images draw from in this frame (p9e_ab.py: none on a retired group's page)
            if (root != null && deck) sb.Append(", \"sheet\": ").Append(SheetPages(root));
            if (fd)
            {
                var t0 = EditorApplication.timeSinceStartup;
                var j = MenuV6FrameDebug.Begin(shot, 50, out var why);
                if (j == null) sb.Append(", \"frameDebugger\": ").Append(Q("not run: " + why));
                else
                {
                    while (!j.Done) yield return null;
                    sb.Append(",\n        \"frameDebugger\": ").Append(j.Json);
                }

                job.FdSeconds = EditorApplication.timeSinceStartup - t0;
                if (MenuV6FrameDebug.ForceOff()) _notes.Add(shot + ": the Frame Debugger was still on after its job (switched off)");
                if (EditorApplication.isPaused) EditorApplication.isPaused = false;
                // the debugger paused and resumed Play: give the Game view one frame back before the next shot
                yield return null;
                yield return new WaitForEndOfFrame();
            }

            sb.Append('}');
        }

        /// <summary>P9e: the active Images under <paramref name="root"/> and the packed sprites they draw, by atlas page, with the
        /// count on a page of a retired group (<see cref="MenuV6Perf.RetiredAtlases"/>: the deck's two), as JSON.</summary>
        static string SheetPages(Transform root)
        {
            var pages = new SortedDictionary<string, int>(StringComparer.Ordinal);
            int images = 0, packed = 0, retired = 0;
            foreach (var img in root.GetComponentsInChildren<Image>(false))
            {
                if (img == null || !img.isActiveAndEnabled) continue;
                images++;
                var sp = img.overrideSprite;   // what it draws: its sprite, unless overridden
                if (sp == null || !sp.packed) continue;
                packed++;
                var tn = sp.texture != null ? sp.texture.name : "(no page)";
                pages[tn] = (pages.TryGetValue(tn, out var k) ? k : 0) + 1;
                foreach (var r in MenuV6Perf.RetiredAtlases)
                    if (tn.IndexOf(r.Name, StringComparison.Ordinal) >= 0)
                    {
                        retired++;
                        break;
                    }
            }

            var sb = new StringBuilder("{\"images\": ").Append(images).Append(", \"packed\": ").Append(packed).Append(", \"onRetiredPages\": ")
                .Append(retired).Append(", \"pages\": {");
            var first = true;
            foreach (var kv in pages)
            {
                sb.Append(first ? "" : ", ").Append(Q(kv.Key)).Append(": ").Append(kv.Value);
                first = false;
            }

            return sb.Append("}}").ToString();
        }

        /// <summary>P9e: each retired Sprite Atlas group (<see cref="MenuV6Perf.RetiredAtlases"/>): "gone", or PRESENT when its
        /// asset, file or .meta is still there.</summary>
        static string RetiredLine()
        {
            var sb = new StringBuilder();
            foreach (var r in MenuV6Perf.RetiredAtlases)
            {
                var left = AssetDatabase.LoadMainAssetAtPath(r.AssetPath) != null || File.Exists(r.AssetPath) || File.Exists(r.AssetPath + ".meta");
                sb.Append(r.Name).Append(": ").Append(left ? "PRESENT" : "gone").Append("; ");
            }

            return sb.ToString();
        }

        /// <summary>P7: a still (as <see cref="Shot"/>) and its count of pure-cyan pixels (the async-compile placeholder).</summary>
        int ShotCyan(string name)
        {
            var tex = ScreenCapture.CaptureScreenshotAsTexture(1);
            var n = 0;
            try
            {
                foreach (var p in tex.GetPixels32())
                    if (p.r <= 8 && p.g >= 247 && p.b >= 247) n++;
                var path = Path.Combine(_out, name + ".png");
                File.WriteAllBytes(path, tex.EncodeToPNG());
                _shots.Add(path);
            }
            catch (Exception ex)
            {
                _notes.Add(name + ": " + ex.Message);
            }
            finally
            {
                Destroy(tex);
            }

            return n;
        }

        /// <summary>P7: MenuCelSmoke's two variants (plain / UNITY_UI_CLIP_RECT) compiled or not in this Editor right now.</summary>
        static string VariantStates()
        {
            Variants(out var state);
            return state;
        }

        /// <summary>P7: true when both MenuCelSmoke variants (plain / UNITY_UI_CLIP_RECT) are compiled in this Editor now;
        /// <paramref name="state"/> is the note.</summary>
        static bool Variants(out string state)
        {
            var sh = CelSmokeShader.Get();
            if (sh == null)
            {
                state = "no shader";
                return false;
            }

            Material plain = null, clip = null;
            try
            {
                plain = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
                clip = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
                clip.EnableKeyword(CelSmokeVariants.ClipKeyword);
                var p = ShaderUtil.IsPassCompiled(plain, 0);
                var c = ShaderUtil.IsPassCompiled(clip, 0);
                state = "plain " + p + " clip " + c + " (anythingCompiling " + ShaderUtil.anythingCompiling + ", hasError " +
                        ShaderUtil.ShaderHasError(sh) + ")";
                return p && c;
            }
            catch (Exception ex)
            {
                state = "probe failed: " + ex.Message;
                return false;
            }
            finally
            {
                if (plain != null) DestroyImmediate(plain);
                if (clip != null) DestroyImmediate(clip);
            }
        }

        /// <summary>Tear the menu down (its overlays, host and canvas), as <see cref="Rebuild"/> does before it builds.</summary>
        static void ClearMenu()
        {
            foreach (var shell in FindObjectsByType<MenuShell>())
                if (shell != null && shell.OverlayOnly)
                    shell.ClearOverlays();
            foreach (var n in new[] { "MainMenuHost", "DiskMenuCanvas" })
                for (var guard = 0; guard < 8; guard++)
                {
                    var go = GameObject.Find(n);
                    if (go == null) break;
                    DestroyImmediate(go);
                }
        }

        /// <summary>Rebuild the menu entered by <paramref name="entry"/> (P2: the handoff / the cold open).</summary>
        static DuelDiskMenuUI RebuildWith(MenuEntry.Mode entry)
        {
            ClearMenu();
            var host = new GameObject("MainMenuHost");
            var menu = host.AddComponent<DuelDiskMenuUI>();
            menu.Entry = entry;
            menu.Build();
            return menu;
        }

        void Finish(bool ok, string fail)
        {
            MenuV6Clock.Unfreeze();
            PuzzleMenu.ForceOff = false;   // Q1: the shipped state
            MenuV6Perf.SetAll(true);   // P8: the shipped state
            WrldzTheme.BatterySaverOverride = null;   // P5: never left on (the player's own setting was never touched)
            SafeArea.Override = null;
            DuelDiskMenuUI.DisassembleFromMap = false;   // Q9n: the TOUCH loader's one-shot flag
            MenuEntry.SetColdOpen();   // Q9n: the D8 handoff's token (KeepTitle), if a step stopped between it and the menu's build
            MenuV6Capture.RunnerDone(ok ? "ok " + _shots.Count + " shots" : "fail: " + fail);
        }

        // ------------------------------------------------------------------ steps

        IEnumerator SetSize(int w, int h)
        {
            if (!GameViewSizer.Set(w, h, out var added, out var why)) _notes.Add("game view " + w + "x" + h + ": " + why);
            if (added >= 0) MenuV6Capture.NoteAddedSize(added);
            yield return Wait(0.6f);
            if (Screen.width != w || Screen.height != h)
                _notes.Add("asked " + w + "x" + h + ", Screen is " + Screen.width + "x" + Screen.height);
        }

        static IEnumerator Wait(float seconds)
        {
            var t = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t < seconds) yield return null;
        }

        /// <summary>Tear down the menu and build it again for the current surface (v6 / legacy is decided at Build),
        /// the way MainMenuBootstrap does.</summary>
        static DuelDiskMenuUI Rebuild()
        {
            foreach (var shell in FindObjectsByType<MenuShell>())
                if (shell != null && shell.OverlayOnly)
                    shell.ClearOverlays();
            foreach (var n in new[] { "MainMenuHost", "DiskMenuCanvas" })
                for (var guard = 0; guard < 8; guard++)
                {
                    var go = GameObject.Find(n);
                    if (go == null) break;
                    DestroyImmediate(go);
                }

            var host = new GameObject("MainMenuHost");
            var menu = host.AddComponent<DuelDiskMenuUI>();
            menu.Build();
            return menu;
        }

        readonly SortedDictionary<string, string> _rigs = new();

        /// <summary>Which rigs run and which kept their P1a still (session.json "rigs").</summary>
        void Rigs(string layout, DuelDiskMenuUI menu)
        {
            var stone = menu != null ? menu.Stone : null;
            if (stone == null || stone.Life == null)
            {
                _rigs[layout] = "no v6 stage";
                return;
            }

            var names = new List<string>();
            foreach (var r in stone.Life.Rigs) names.Add(r.Name);
            _rigs[layout] = "running: " + string.Join(" ", names) + (stone.RigsKept.Count > 0 ? "; kept the P1a still: " + string.Join(" ", stone.RigsKept) : "");
        }

        // the page's full-page state shots (out_p1b/rigs/<layout>/shots): every control hovered (settled), two presses
        // (one recess, the door) 0.1 s old, and THE PHARAOH'S VOICE at u .2 / .9 / 1.5 / 2.0 of its typing cycle.
        // QUIT (the DOM hover plate) and the Ring echo (glow + sway) have no page shot: they are shot too, so every hover
        // state the owner can reach has a still (checked by eye against the page's hover rules).
        static readonly (string control, string id)[] HoverShots =
        {
            ("Dest_DECK", "deck"), ("Dest_BAG", "bag"), ("Dest_STORY", "story"), ("Dest_BAZAAR", "bazaar"), ("Tert_VIEW", "view"),
            ("Tert_SET", "set"), ("Hero", "door"), ("DeckPlaque", "box"), ("MapBack", "map"), ("Quit", "quit"),
            ("RingEcho", "ring")
        };

        IEnumerator States(string layout, DuelDiskMenuUI menu)
        {
            var stone = menu != null ? menu.Stone : null;
            if (stone == null) yield break;
            MenuV6Clock.Freeze(2.8f);
            foreach (var (control, id) in HoverShots)
            {
                if (!stone.ForceState(control, 9, double.NaN))
                {
                    _notes.Add(layout + " hover " + control + ": no state");
                    continue;
                }

                yield return Wait(0.5f);   // the CSS transitions run on wall-clock time (the page's shots wait 450 ms)
                yield return new WaitForEndOfFrame();
                Shot(layout + "_hov_" + id + "_t2.8", 1);
                stone.ForceState(control, double.NaN, double.NaN);
            }

            foreach (var (control, id) in new[] { ("Dest_DECK", "deck"), ("Hero", "door") })
            {
                if (!stone.ForceState(control, 9, 0.1)) continue;
                yield return Wait(0.5f);
                yield return new WaitForEndOfFrame();
                Shot(layout + "_press_" + id + "_a0.10_t2.8", 1);
                stone.ForceState(control, double.NaN, double.NaN);
            }

            yield return Wait(0.5f);
            foreach (var u in new[] { 0.2f, 0.9f, 1.5f, 2.0f })
            {
                MenuV6Clock.Freeze(28f + u);
                yield return null;
                yield return new WaitForEndOfFrame();
                Shot(layout + "_voice_u" + u.ToString("0.000", CultureInfo.InvariantCulture), 1);
            }

            MenuV6Clock.Freeze(2.8f);
            yield return null;
        }

        IEnumerator Routes(DuelDiskMenuUI menu, IDictionary<string, string> table)
        {
            foreach (var name in new[]
                     {
                         "Dest_DECK", "Dest_BAG", "Dest_STORY", "Dest_BAZAAR", "Tert_VIEW", "Tert_SET", "Quit",
                         "DeckPlaque", "FaceHost"   // Q6a: no "Hero": the centre door is WORLD MAP (step 4)
                     })
            {
                var t = Find(menu.MenuCanvas, name);
                if (t == null)
                {
                    if (name != "DeckPlaque") table[name] = "missing";
                    continue;
                }

                Click(t.gameObject);
                yield return null;
                yield return null;
                table[name] = Describe(menu);
                // P3: a recess ledger's CTA is today's route (the legacy menu takes it at once)
                if (table[name].StartsWith("sheet Recess_", StringComparison.Ordinal))
                {
                    var cta = Find(menu.MenuCanvas, "Cta");
                    var cb = cta != null ? cta.GetComponent<Button>() : null;
                    if (cb != null)
                    {
                        cb.onClick.Invoke();
                        yield return null;
                        yield return null;
                        table[name] += " → " + Describe(menu);
                    }
                }

                Close(menu);
                yield return null;
            }
        }

        static string Describe(DuelDiskMenuUI menu)
        {
            foreach (var pop in new[] { "Popover_DuelChoice", "Popover_QuitConfirm" })
                if (Find(menu.MenuCanvas, pop) != null)
                    return "popover " + pop.Substring("Popover_".Length);
            // P3: a ledger / Ring sheet over the Stone
            var sheet = menu.Sheet;
            if (sheet != null && sheet.Host != null)
                return "sheet " + sheet.Host.name.Replace("Popover_", "");
            foreach (var shell in FindObjectsByType<MenuShell>())
            {
                if (shell == null || !shell.OverlayOnly || shell.ModalHost == null || shell.ModalHost.childCount == 0) continue;
                var first = shell.ModalHost.GetChild(0);
                return "overlay " + first.name;
            }

            var av = FindAnyObjectByType<AvatarCustomizerUI>();
            if (av != null && av.isActiveAndEnabled) return "avatar customizer";
            return "nothing opened";
        }

        static void Close(DuelDiskMenuUI menu)
        {
            // every popover / v6.3 sheet host (P3: Popover_Recess_*, Popover_WorldMap); a sheet put back the Stone as it goes
            var pops = new List<GameObject>();
            var root = menu != null ? menu.MenuCanvas : null;
            if (root != null)
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t != null && t.name.StartsWith("Popover_", StringComparison.Ordinal))
                        pops.Add(t.gameObject);
            foreach (var p in pops)
                if (p != null) DestroyImmediate(p);

            foreach (var shell in FindObjectsByType<MenuShell>())
                if (shell != null && shell.OverlayOnly)
                    shell.ClearOverlays();
            var av = FindAnyObjectByType<AvatarCustomizerUI>();
            if (av != null) av.HideAll();
        }

        static void Click(GameObject go)
        {
            var es = EventSystem.current != null ? EventSystem.current : FindAnyObjectByType<EventSystem>();
            var ped = new PointerEventData(es) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(go, ped, ExecuteEvents.pointerClickHandler);
        }

        static Transform Find(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (var i = 0; i < root.childCount; i++)
            {
                var hit = Find(root.GetChild(i), name);
                if (hit != null) return hit;
            }

            return null;
        }

        void Shot(string name, int scale)
        {
            var tex = ScreenCapture.CaptureScreenshotAsTexture(Mathf.Max(1, scale));
            try
            {
                var path = Path.Combine(_out, name + ".png");
                File.WriteAllBytes(path, tex.EncodeToPNG());
                _shots.Add(path);
            }
            catch (Exception ex)
            {
                _notes.Add(name + ": " + ex.Message);
            }
            finally
            {
                Destroy(tex);
            }
        }

        /// <summary>One recording frame at half size (2×2 box filter on the CPU; no RenderTexture), as JPEG.</summary>
        void Frame(string path)
        {
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                FrameOf(tex, path);
            }
            finally
            {
                Destroy(tex);
            }
        }

        /// <summary>A recording frame from a screen already captured (Q9n: a still grabbed inside a recording is also its frame).</summary>
        void FrameOf(Texture2D tex, string path)
        {
            Texture2D half = null;
            try
            {
                int w = tex.width / 2, h = tex.height / 2;
                var src = tex.GetPixels32();
                var dst = new Color32[w * h];
                var sw = tex.width;
                for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    var a = src[(2 * y) * sw + 2 * x];
                    var b = src[(2 * y) * sw + 2 * x + 1];
                    var c = src[(2 * y + 1) * sw + 2 * x];
                    var d = src[(2 * y + 1) * sw + 2 * x + 1];
                    dst[y * w + x] = new Color32((byte)((a.r + b.r + c.r + d.r + 2) >> 2),
                        (byte)((a.g + b.g + c.g + d.g + 2) >> 2), (byte)((a.b + b.b + c.b + d.b + 2) >> 2), 255);
                }

                half = new Texture2D(w, h, TextureFormat.RGB24, false);
                half.SetPixels32(dst);
                half.Apply(false);
                File.WriteAllBytes(path, half.EncodeToJPG(88));
                if (_first)
                {
                    _first = false;
                    _shots.Add(path);
                }
            }
            catch (Exception ex)
            {
                _notes.Add("frame " + Path.GetFileName(path) + ": " + ex.Message);
            }
            finally
            {
                if (half != null) Destroy(half);
            }
        }

        /// <summary>Every named RectTransform under the menu canvas → screen rect, bottom-left origin
        /// ({"screen":[W,H],"origin":"bottom-left","rects":{path:[x,y,w,h]}}, the compare.py contract).</summary>
        void Rects(string name, DuelDiskMenuUI menu) => Rects(name, menu != null ? menu.MenuCanvas : null);

        /// <summary>Every named RectTransform's screen rect under <paramref name="root"/> (P4: the hall's own root).</summary>
        void Rects(string name, Transform root)
        {
            var sb = new StringBuilder();
            sb.Append("{\"screen\": [").Append(Screen.width).Append(", ").Append(Screen.height)
                .Append("], \"origin\": \"bottom-left\", \"rects\": {");
            var first = true;
            var corners = new Vector3[4];
            if (root != null)
                foreach (var rt in root.GetComponentsInChildren<RectTransform>(true))
                {
                    if (rt == null || !rt.gameObject.activeInHierarchy) continue;
                    rt.GetWorldCorners(corners);
                    var x0 = Mathf.Min(corners[0].x, corners[2].x);
                    var y0 = Mathf.Min(corners[0].y, corners[2].y);
                    var x1 = Mathf.Max(corners[0].x, corners[2].x);
                    var y1 = Mathf.Max(corners[0].y, corners[2].y);
                    if (!first) sb.Append(", ");
                    first = false;
                    sb.Append(Q(PathOf(rt, root))).Append(": [").Append(F(x0)).Append(", ").Append(F(y0))
                        .Append(", ").Append(F(x1 - x0)).Append(", ").Append(F(y1 - y0)).Append("]");
                }

            sb.Append("}}\n");
            try { File.WriteAllText(Path.Combine(_out, name + ".rects.json"), sb.ToString()); }
            catch (Exception ex) { _notes.Add(name + " rects: " + ex.Message); }
        }

        static string PathOf(Transform t, Transform root)
        {
            var s = t.name;
            var p = t.parent;
            while (p != null && t != root)
            {
                s = p.name + "/" + s;
                if (p == root) break;
                p = p.parent;
            }

            return s;
        }

        static string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        static string Q(string s)
        {
            if (s == null) return "null";
            var sb = new StringBuilder("\"");
            foreach (var c in s)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }

            return sb.Append('"').ToString();
        }

        static string Map(IDictionary<string, string> d)
        {
            var parts = new List<string>();
            foreach (var kv in d) parts.Add(Q(kv.Key) + ": " + Q(kv.Value));
            return "{" + string.Join(", ", parts) + "}";
        }
    }

    /// <summary>
    /// The Game view's size list through reflection (internal Editor API: GameViewSizes / GameViewSizeGroup /
    /// GameView.selectedSizeIndex; BUILD_PLAN §5.5 "guess: to be proven in P1"). Every call fails soft: a false
    /// return is logged in session.json and the capture continues at whatever size the view has.
    /// </summary>
    static class GameViewSizer
    {
        static readonly Assembly Ed = typeof(Editor).Assembly;
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        static EditorWindow View()
        {
            var t = Ed.GetType("UnityEditor.GameView");
            if (t == null) return null;
            var all = Resources.FindObjectsOfTypeAll(t);
            return all.Length > 0 ? all[0] as EditorWindow : null;
        }

        static object Group()
        {
            var sizes = Ed.GetType("UnityEditor.GameViewSizes");
            if (sizes == null) return null;
            var single = typeof(ScriptableSingleton<>).MakeGenericType(sizes);
            var inst = single.GetProperty("instance", Any)?.GetValue(null);
            return inst == null ? null : sizes.GetProperty("currentGroup", Any)?.GetValue(inst);
        }

        public static int SelectedIndex()
        {
            try
            {
                var v = View();
                var p = v != null ? v.GetType().GetProperty("selectedSizeIndex", Any) : null;
                return p != null ? (int)p.GetValue(v) : -1;
            }
            catch
            {
                return -1;
            }
        }

        public static bool Select(int index)
        {
            try
            {
                var v = View();
                if (v == null || index < 0) return false;
                var m = v.GetType().GetMethod("SizeSelectionCallback", Any);
                if (m != null)
                {
                    m.Invoke(v, new object[] { index, null });
                    return true;
                }

                var p = v.GetType().GetProperty("selectedSizeIndex", Any);
                if (p == null || !p.CanWrite) return false;
                p.SetValue(v, index);
                v.Repaint();
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Select a fixed w×h size, adding a custom one when the list has none. <paramref name="added"/> is the
        /// new entry's index (to remove at the end) or −1.</summary>
        public static bool Set(int w, int h, out int added, out string why)
        {
            added = -1;
            why = null;
            try
            {
                var g = Group();
                if (g == null)
                {
                    why = "GameViewSizes.currentGroup not reachable";
                    return false;
                }

                var gt = g.GetType();
                var count = (int)gt.GetMethod("GetTotalCount", Any).Invoke(g, null);
                var get = gt.GetMethod("GetGameViewSize", Any);
                var sizeType = Ed.GetType("UnityEditor.GameViewSizeType");
                var fixedRes = Enum.Parse(sizeType, "FixedResolution");
                for (var i = 0; i < count; i++)
                {
                    var s = get.Invoke(g, new object[] { i });
                    var st = s.GetType();
                    if ((int)st.GetProperty("width", Any).GetValue(s) == w &&
                        (int)st.GetProperty("height", Any).GetValue(s) == h &&
                        Equals(st.GetProperty("sizeType", Any).GetValue(s), fixedRes))
                        return Select(i) || Fail("could not select #" + i, out why);
                }

                var gvs = Ed.GetType("UnityEditor.GameViewSize");
                var size = Activator.CreateInstance(gvs, fixedRes, w, h, "WRLDZ capture " + w + "x" + h);
                gt.GetMethod("AddCustomSize", Any).Invoke(g, new[] { size });
                added = count;
                return Select(count) || Fail("added #" + count + " but could not select it", out why);
            }
            catch (Exception ex)
            {
                why = ex.GetType().Name + ": " + ex.Message;
                return false;
            }
        }

        public static bool RemoveCustom(int totalIndex)
        {
            try
            {
                var g = Group();
                if (g == null) return false;
                g.GetType().GetMethod("RemoveCustomSize", Any).Invoke(g, new object[] { totalIndex });
                return true;
            }
            catch
            {
                return false;
            }
        }

        static bool Fail(string msg, out string why)
        {
            why = msg;
            return false;
        }
    }
}
