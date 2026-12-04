#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using MushroomSurvival.ClientUI;
using UnityEngine;
using UnityEngine.UI;

namespace MushroomSurvival
{
    /// <summary>
    /// Two copies on one PC without any smoke role, so both start the way a developer starts them and use Unity
    /// Relay: --smoke-same-pc-host &lt;file&gt; writes its room code, --smoke-same-pc-guest &lt;file&gt; joins it through
    /// the menu. Both must end up in one room of two.
    /// </summary>
    public sealed class SamePcSmokeProbe : MonoBehaviour
    {
        private const string HostArgument = "--smoke-same-pc-host";
        private const string GuestArgument = "--smoke-same-pc-guest";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Value(HostArgument) != null || Value(GuestArgument) != null)
                DontDestroyOnLoad(new GameObject(nameof(SamePcSmokeProbe)).AddComponent<SamePcSmokeProbe>());
        }

        private static string Value(string name)
        {
            var arguments = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(arguments, name);
            return at >= 0 && at + 1 < arguments.Length ? arguments[at + 1] : null;
        }

        private IEnumerator Start()
        {
            Application.runInBackground = true;
            bool host = Value(HostArgument) != null;
            string file = Value(host ? HostArgument : GuestArgument);
            SessionManager session = null;
            yield return Wait("the own room", 60f, () =>
            {
                session = FindFirstObjectByType<SessionManager>();
                return session != null && session.State.Status == SessionStatus.Lobby;
            });
            Debug.Log($"MUSHROOM_SAME_PC_STEP instance suffix='{LocalInstance.Suffix}' " +
                      $"profile={ClientProfileStore.SaveFilePath}");
            yield return new WaitForSeconds(2f);
            if (host)
                File.WriteAllText(file, session.State.JoinCode);
            else
            {
                string code = File.ReadAllText(file).Trim();
                GameObject.Find("Button_Room").GetComponent<Button>().onClick.Invoke();
                yield return null;
                GameObject.Find("Input_RoomCode").GetComponent<InputField>().text = code;
                GameObject.Find("Button_ConfirmRoomCode").GetComponent<Button>().onClick.Invoke();
            }
            yield return Wait("two players in one room", 60f, () =>
                session.State.Status == SessionStatus.Lobby && session.State.PlayerCount == 2 &&
                session.State.LocalIsHost == host);
            Debug.Log($"MUSHROOM_SAME_PC_PASSED host={host} room={session.State.JoinCode} players=2");
            yield return new WaitForSeconds(host ? 6f : 2f);
            Application.Quit(0);
        }

        private IEnumerator Wait(string what, float seconds, Func<bool> done)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                if (Time.realtimeSinceStartup > until)
                {
                    var session = FindFirstObjectByType<SessionManager>();
                    Debug.LogError("MUSHROOM_SMOKE_FAILED same-pc timed out waiting for " + what + "; " +
                                   (session != null ? $"{session.State.Status} {session.State.Message}" : "no session"));
                    StopAllCoroutines();
                    Application.Quit(1);
                    yield break;
                }
                yield return null;
            }
        }
    }
}
#endif
