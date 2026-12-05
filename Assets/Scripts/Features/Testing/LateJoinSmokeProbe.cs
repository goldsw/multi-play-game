#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace MushroomSurvival
{
    /// <summary>
    /// The 4 peers run with --smoke-late-join-wait and stay in their match. A fifth player (--smoke-client or
    /// --smoke-relay-client with --smoke-late-join) started then searches the room through the menu and must be told
    /// that the match has already started.
    /// Optional --smoke-late-join-shot &lt;dir&gt; (rendering mode) saves the popup.
    /// </summary>
    public sealed class LateJoinSmokeProbe : MonoBehaviour
    {
        private SessionManager session;

        public static bool IsRequested => Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-late-join") >= 0;
        public static bool IsAwaited => Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-late-join-wait") >= 0;

        public void Initialize(SessionManager manager, string joinCode)
        {
            session = manager;
            StartCoroutine(Run(joinCode));
        }

        private IEnumerator Run(string joinCode)
        {
            yield return new WaitForSeconds(2f);
            if (!Press("Button_Room"))
                yield break;
            yield return null;
            var input = GameObject.Find("Input_RoomCode");
            if (input == null)
            {
                Fail("the room search did not open.");
                yield break;
            }
            input.GetComponent<InputField>().text = joinCode;
            if (!Press("Button_ConfirmRoomCode"))
                yield break;

            float until = Time.realtimeSinceStartup + 45f;
            while (GameObject.Find("RoomSearchPopup") == null)
            {
                if (Time.realtimeSinceStartup > until)
                {
                    Fail($"the join failure popup did not appear; status={session.State.Status} " +
                         $"message={session.State.Message}");
                    yield break;
                }
                yield return null;
            }
            yield return new WaitForSeconds(2f);
            var hint = GameObject.Find("Hint");
            string shown = hint != null ? hint.GetComponent<Text>().text : "";
            if (shown != ConnectionRejection.MatchInProgress || session.JoinRejection != ConnectionRejection.MatchInProgress)
            {
                Fail($"the popup says '{shown}', rejection='{session.JoinRejection}', message={session.State.Message}");
                yield break;
            }
            var arguments = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(arguments, "--smoke-late-join-shot");
            if (at >= 0 && at + 1 < arguments.Length)
            {
                Directory.CreateDirectory(arguments[at + 1]);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(arguments[at + 1], "late-join.png"));
                yield return new WaitForSeconds(1f);
            }
            Debug.Log($"MUSHROOM_LATE_JOIN_PASSED popup='{shown}' status={session.State.Status}");
            Application.Quit(0);
        }

        private static bool Press(string name)
        {
            var target = GameObject.Find(name);
            if (target == null || !target.TryGetComponent<Button>(out var button) || !button.interactable)
            {
                Fail(name + " cannot be pressed.");
                return false;
            }
            button.onClick.Invoke();
            return true;
        }

        private static void Fail(string message)
        {
            Debug.LogError("MUSHROOM_SMOKE_FAILED late-join " + message);
            Application.Quit(1);
        }
    }
}
#endif
