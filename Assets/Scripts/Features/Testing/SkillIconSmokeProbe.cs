#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival
{
    /// <summary>
    /// 4 peers (--smoke-skill-icons [dir]). The host gives every peer a different character skill; each peer casts its
    /// own and follows its button through Ready, Using, (Ready while charges remain,) Cooldown and Ready on host time,
    /// capturing the game view of the first three. The host then repeats the walk with the tagger skill, which has no
    /// art set. With a graphics device the shots are saved to the directory.
    /// </summary>
    public sealed class SkillIconSmokeProbe : MonoBehaviour
    {
        private static readonly string[] Skills = { "SK002", "SK004", "SK001", "SK003" };
        private static readonly string[] Names = { "cat", "duck", "dog", "bunny" };

        private NetworkManager network;
        private InGameCooldownHud hud;
        private SkillCaster caster;
        private string directory;
        private bool failed;

        public void Initialize(NetworkManager manager)
        {
            network = manager;
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "--smoke-skill-icons");
            directory = at >= 0 && at + 1 < args.Length && !args[at + 1].StartsWith("-")
                ? args[at + 1] : Path.Combine(Application.persistentDataPath, "skill-icon-shots");
            Directory.CreateDirectory(directory);
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            int index = (int)network.LocalClientId;
            var player = network.LocalClient.PlayerObject;
            caster = player.GetComponent<SkillCaster>();
            hud = FindFirstObjectByType<InGameCooldownHud>();
            yield return new WaitForSeconds(1f);
            if (network.IsServer)
            {
                foreach (var client in network.ConnectedClientsList)
                {
                    var other = client.PlayerObject.GetComponent<SkillCaster>();
                    other.SetTagger(false);
                    other.SetRunnerSkill(Skills[(int)client.ClientId]);
                }
            }
            // Apart and facing the same way, so nobody's projectile stuns anyone.
            Teleport(player, new Vector3(-6f + 4f * index, player.transform.position.y, -4f));

            yield return Wait("the assigned skill", 8f,
                () => !caster.IsTagger && caster.Skill.SkillId == Skills[index] && Is(SkillIconState.Ready));
            if (failed) yield break;
            yield return new WaitForSeconds(2f);
            var skill = caster.Skill;
            string name = Names[index];
            if (!Check(skill.Icons.IsComplete && Shows(skill.Icons.Ready) && hud.SkillIcon.FillSprite == null &&
                    hud.SkillIcon.RingVisible == skill.Charges > 1, "ready art"))
                yield break;
            yield return Capture(name + "-ready.png");

            for (int cast = 1; cast <= skill.Charges; cast++)
            {
                yield return CastAndFollow(skill, cast == 1 ? name + "-using.png" : null);
                if (failed) yield break;
                int left = skill.Charges - cast;
                if (left == 0)
                    break;
                if (!Check(Is(SkillIconState.Ready) && Shows(skill.Icons.Ready) && hud.SkillIcon.RingVisible &&
                        Mathf.Approximately(hud.SkillIcon.RingAmount, (float)left / skill.Charges),
                        $"ready with {left}/{skill.Charges} charges"))
                    yield break;
                yield return new WaitForSeconds(1.2f);
            }

            if (!Check(Is(SkillIconState.Cooldown) && Shows(skill.Icons.Cooldown) &&
                    hud.SkillIcon.FillSprite == skill.Icons.Ready, "cooldown art"))
                yield break;
            float startFill = hud.SkillIcon.FillAmount;
            yield return Wait("half of the cooldown", skill.CooldownSeconds, () => hud.SkillIcon.FillAmount >= 0.5f);
            if (failed) yield break;
            float middle = hud.SkillIcon.FillAmount;
            if (!Check(startFill < 0.3f && middle < 0.56f, $"fill {startFill:F2} then {middle:F2}"))
                yield break;
            yield return Capture(name + "-cooldown.png");

            double readyAt = Enumerable.Range(0, skill.Charges).Min(charge => caster.GetRechargeEnd(charge));
            float lastFill = middle;
            bool rising = true;
            yield return Wait("the recharge", skill.CooldownSeconds, () =>
            {
                if (!Is(SkillIconState.Cooldown))
                    return true;
                rising &= hud.SkillIcon.FillAmount >= lastFill - 0.01f;
                lastFill = hud.SkillIcon.FillAmount;
                return false;
            });
            if (failed) yield break;
            double late = network.ServerTime.Time - readyAt;
            if (!Check(Is(SkillIconState.Ready) && Shows(skill.Icons.Ready) && hud.SkillIcon.FillSprite == null &&
                    rising && lastFill > 0.97f && Math.Abs(late) < 0.3d,
                    $"back to ready: fill reached {lastFill:F2}, rising={rising}, {late:F2}s after the charge end"))
                yield break;
            Step($"recharged on host time ({late:F2}s), fill {startFill:F2} -> {middle:F2} -> {lastFill:F2}");

            if (network.IsServer)
                yield return VerifyTagger(player);
            if (failed) yield break;
            Debug.Log($"MUSHROOM_SKILLICON_PASSED peer={network.LocalClientId} skill={skill.SkillId} dir={directory}");
            // The rabbit finishes last by its effect time; the host outlasts every guest.
            yield return new WaitForSeconds(network.IsServer ? 12f : 5f);
            Application.Quit(0);
        }

        private IEnumerator VerifyTagger(NetworkObject player)
        {
            caster.SetTagger(true);
            yield return Wait("the tagger button", 3f,
                () => caster.IsTagger && Is(SkillIconState.Ready) && Shows(caster.Skill.SkillIcon));
            if (failed) yield break;
            var skill = caster.Skill;
            yield return new WaitForSeconds(0.5f);
            if (!Check(!skill.Icons.IsComplete && hud.SkillIcon.RingVisible &&
                    Mathf.Approximately(hud.SkillIcon.RingAmount, 1f), "tagger ready gauge"))
                yield break;
            yield return Capture("tagger-ready.png");
            for (int cast = 1; cast <= skill.Charges; cast++)
            {
                yield return CastAndFollow(skill, null);
                if (failed) yield break;
                // Step off the trap before it arms.
                Teleport(player, player.transform.position + new Vector3(0f, 0f, 2.5f));
                yield return new WaitForSeconds(0.2f);
                int left = skill.Charges - cast;
                if (!Check(Is(left > 0 ? SkillIconState.Ready : SkillIconState.Cooldown) && Shows(skill.SkillIcon) &&
                        hud.SkillIcon.FillSprite == null &&
                        Mathf.Abs(hud.SkillIcon.RingAmount - (float)left / skill.Charges) < 0.01f,
                        $"tagger with {left}/{skill.Charges} charges"))
                    yield break;
            }
            yield return Capture("tagger-cooldown.png");
        }

        /// <summary>Casts once, then checks the in-use art and that it ends the skill's using time after the cast.</summary>
        private IEnumerator CastAndFollow(SkillDefinition skill, string shot)
        {
            caster.RequestCast();
            yield return Wait("the in-use state", 3f, () => Is(SkillIconState.Using));
            if (failed) yield break;
            double lastEnd = Enumerable.Range(0, skill.Charges).Max(charge => caster.GetRechargeEnd(charge));
            double endsAt = skill.CooldownAfterEffect ? caster.ActiveEndsAt : lastEnd - skill.CooldownSeconds + skill.UsingSeconds;
            var art = skill.Icons.IsComplete ? skill.Icons.InUse : skill.SkillIcon;
            if (!Check(Shows(art) && hud.SkillIcon.FillSprite == null, "in-use art"))
                yield break;
            if (skill.CooldownAfterEffect &&
                !Check(hud.SkillIcon.RingVisible && hud.SkillIcon.RingAmount > 0.5f, "effect gauge"))
                yield break;
            if (shot != null)
                yield return Capture(shot);
            yield return Wait("the end of the in-use state", skill.UsingSeconds + 2f, () => !Is(SkillIconState.Using));
            if (failed) yield break;
            double late = network.ServerTime.Time - endsAt;
            // A capture can hold the frame back, so only the shot cast gets more room.
            if (!Check(late > -0.01d && late < (shot != null ? 0.5d : 0.2d), $"in-use ended {late:F2}s off"))
                yield break;
            Step($"{skill.SkillId} in use for {skill.UsingSeconds:F2}s (ended {late:F2}s after), now {hud.SkillIcon.State}");
        }

        private bool Is(SkillIconState state) => hud.SkillIcon.State == state;
        private bool Shows(Sprite sprite) => sprite != null && hud.SkillIcon.ShownSprite == sprite;

        private void Step(string message) =>
            Debug.Log($"MUSHROOM_SKILLICON_STEP peer={network.LocalClientId} {message}");

        private IEnumerator Capture(string file)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                yield break;
            Debug.developerConsoleVisible = false; // peers on one desktop collide on the profile file
            yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(directory, file), texture.EncodeToPNG());
            Destroy(texture);
            Step($"shot {file} state={hud.SkillIcon.State} fill={hud.SkillIcon.FillAmount:F2}");
        }

        private static void Teleport(NetworkObject player, Vector3 target)
        {
            var body = player.GetComponent<Rigidbody>();
            body.linearVelocity = Vector3.zero;
            body.position = target;
            player.GetComponent<OwnerNetworkTransform>()
                .Teleport(target, player.transform.rotation, player.transform.localScale);
        }

        private IEnumerator Wait(string what, float seconds, Func<bool> done)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                if (Time.realtimeSinceStartup > until)
                {
                    Check(false, "timed out waiting for " + what);
                    yield break;
                }
                yield return null;
            }
        }

        private bool Check(bool passed, string what)
        {
            if (passed)
                return true;

            failed = true;
            Debug.LogError($"MUSHROOM_SMOKE_FAILED skill icon peer={network.LocalClientId} skill={caster.Skill?.SkillId} " +
                           $"state={hud.SkillIcon.State} {what}");
            Application.Quit(1);
            return false;
        }
    }
}
#endif
