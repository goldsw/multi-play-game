using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace MushroomSurvival.ClientUI
{
    // CSV 파일로 저장하는 로컬 사용자 데이터입니다.
    [Serializable]
    public sealed class ClientProfile
    {
        public int schemaVersion = 1;
        // 이전 저장 형식의 재화·보유 목록입니다. 처음 한 번 PlayerWallet으로 옮기며 더 이상 저장하지 않습니다.
        public int softCurrency;
        public ClientCharacterId selectedCharacter = ClientCharacterId.Dog;
        public List<string> ownedCosmeticIds = new List<string>();
        public List<ClientCharacterLoadout> characterLoadouts = new List<ClientCharacterLoadout>();
        [Range(0, 1)] public float masterVolume = 1f;
        [Range(0, 1)] public float musicVolume = .8f;
        [Range(0, 1)] public float effectsVolume = 1f;
        [Range(0, 2)] public int languageIndex;

        public ClientCharacterLoadout LoadoutFor(ClientCharacterId id)
        {
            return characterLoadouts != null
                ? characterLoadouts.Find(loadout => loadout != null && loadout.character == id)
                : null;
        }
    }

    /// <summary>프로필을 CSV로 저장하고 불러옵니다. Unity UI 오브젝트는 다루지 않습니다.</summary>
    public sealed class ClientProfileStore
    {
        // Development copies running side by side on one PC each keep their own file.
        private static string FileName => "client-profile" + MushroomSurvival.LocalInstance.Suffix + ".csv";
        private ClientMenuCatalog catalog;
        public ClientProfile Profile { get; private set; }
        public static string SaveFilePath => Path.Combine(Application.persistentDataPath, FileName);
        public event Action<ClientProfile> Changed;

        public void Initialize(ClientMenuCatalog menuCatalog)
        {
            catalog = menuCatalog;
            Profile = Load();
            Normalize();
            MushroomSurvival.PlayerWallet.ImportOnce(Profile.softCurrency, Profile.ownedCosmeticIds);
            Save();
        }

        public void SelectCharacter(ClientCharacterId id)
        {
            if (catalog == null || catalog.FindCharacter(id) == null) return;
            Update(profile => profile.selectedCharacter = id);
        }

        public ClientCharacterLoadout LoadoutFor(ClientCharacterId character)
        {
            return Profile != null ? Profile.LoadoutFor(character) : null;
        }

        public void SetVolumes(float master, float music, float effects)
        {
            Update(profile =>
            {
                profile.masterVolume = Mathf.Clamp01(master);
                profile.musicVolume = Mathf.Clamp01(music);
                profile.effectsVolume = Mathf.Clamp01(effects);
            });
        }

        public void SetLanguageIndex(int index)
        {
            Update(profile => profile.languageIndex = Mathf.Clamp(index, 0, 2));
        }

        internal void Update(Action<ClientProfile> update)
        {
            if (Profile == null) return;
            update?.Invoke(Profile);
            Normalize();
            Save();
            Changed?.Invoke(Profile);
        }

        private ClientProfile Load()
        {
            if (!File.Exists(SaveFilePath)) return NewProfile();
            try
            {
                var profile = NewProfile();
                foreach (var row in ParseCsv(File.ReadAllText(SaveFilePath, Encoding.UTF8)))
                {
                    if (row.Count == 0) continue;
                    switch (row[0])
                    {
                        case "profile":
                            ReadProfileValue(profile, row);
                            break;
                        case "owned":
                            if (row.Count > 1 && !string.IsNullOrEmpty(row[1])) profile.ownedCosmeticIds.Add(row[1]);
                            break;
                        case "loadout":
                            ReadLoadout(profile, row);
                            break;
                    }
                }
                return profile;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Could not read client profile CSV; using defaults. " + exception.Message);
                return NewProfile();
            }
        }

        private static void ReadProfileValue(ClientProfile profile, List<string> row)
        {
            if (row.Count < 3) return;
            var value = row[2];
            switch (row[1])
            {
                case "schemaVersion": int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out profile.schemaVersion); break;
                case "softCurrency": int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out profile.softCurrency); break;
                case "selectedCharacter":
                    if (Enum.TryParse(value, true, out ClientCharacterId character)) profile.selectedCharacter = character;
                    break;
                case "masterVolume": float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out profile.masterVolume); break;
                case "musicVolume": float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out profile.musicVolume); break;
                case "effectsVolume": float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out profile.effectsVolume); break;
                case "languageIndex": int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out profile.languageIndex); break;
            }
        }

        private static void ReadLoadout(ClientProfile profile, List<string> row)
        {
            if (row.Count < 5 || !Enum.TryParse(row[1], true, out ClientCharacterId character)) return;
            profile.characterLoadouts.Add(new ClientCharacterLoadout
            {
                character = character,
                equippedSkinId = row[2],
                equippedVoiceId = row[3],
                equippedVictoryPoseId = row[4]
            });
        }

        private ClientProfile NewProfile()
        {
            return new ClientProfile { softCurrency = catalog != null ? Mathf.Max(0, catalog.startingCurrency) : 0 };
        }

        private void Normalize()
        {
            if (Profile == null) Profile = NewProfile();
            Profile.schemaVersion = 1;
            Profile.softCurrency = Mathf.Max(0, Profile.softCurrency);
            if (Profile.ownedCosmeticIds == null) Profile.ownedCosmeticIds = new List<string>();
            if (Profile.characterLoadouts == null) Profile.characterLoadouts = new List<ClientCharacterLoadout>();
            Profile.masterVolume = Mathf.Clamp01(Profile.masterVolume);
            Profile.musicVolume = Mathf.Clamp01(Profile.musicVolume);
            Profile.effectsVolume = Mathf.Clamp01(Profile.effectsVolume);
            Profile.languageIndex = Mathf.Clamp(Profile.languageIndex, 0, 2);
            if (catalog == null) return;
            if (catalog.characters != null)
                foreach (var character in catalog.characters)
                    if (character != null && LoadoutFor(character.id) == null)
                        Profile.characterLoadouts.Add(new ClientCharacterLoadout { character = character.id });
            // A save can still name an item that has since left the catalog; that character goes back to the default.
            foreach (var loadout in Profile.characterLoadouts)
            {
                if (loadout == null) continue;
                loadout.equippedSkinId = Known(loadout.equippedSkinId, ClientCosmeticKind.Skin,
                    ClientMenuCatalog.DefaultSkinId);
                loadout.equippedVoiceId = Known(loadout.equippedVoiceId, ClientCosmeticKind.Voice,
                    ClientMenuCatalog.DefaultVoiceId);
                loadout.equippedVictoryPoseId = Known(loadout.equippedVictoryPoseId, ClientCosmeticKind.VictoryPose,
                    ClientMenuCatalog.DefaultVictoryPoseId);
            }
        }

        private string Known(string id, ClientCosmeticKind kind, string fallback) =>
            catalog.FindCosmetic(id)?.kind == kind ? id : fallback;

        private void Save()
        {
            var folder = Path.GetDirectoryName(SaveFilePath);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            var csv = new StringBuilder();
            AppendRow(csv, "record", "key", "value1", "value2", "value3");
            AppendRow(csv, "profile", "schemaVersion", Profile.schemaVersion.ToString(CultureInfo.InvariantCulture));
            AppendRow(csv, "profile", "selectedCharacter", Profile.selectedCharacter.ToString());
            AppendRow(csv, "profile", "masterVolume", Profile.masterVolume.ToString("R", CultureInfo.InvariantCulture));
            AppendRow(csv, "profile", "musicVolume", Profile.musicVolume.ToString("R", CultureInfo.InvariantCulture));
            AppendRow(csv, "profile", "effectsVolume", Profile.effectsVolume.ToString("R", CultureInfo.InvariantCulture));
            AppendRow(csv, "profile", "languageIndex", Profile.languageIndex.ToString(CultureInfo.InvariantCulture));
            foreach (var loadout in Profile.characterLoadouts)
                if (loadout != null)
                    AppendRow(csv, "loadout", loadout.character.ToString(), loadout.equippedSkinId, loadout.equippedVoiceId, loadout.equippedVictoryPoseId);

            try
            {
                File.WriteAllText(SaveFilePath, csv.ToString(), new UTF8Encoding(false));
            }
            catch (Exception exception)
            {
                Debug.LogError("Could not save client profile CSV at " + SaveFilePath + ". " + exception.Message);
            }
        }

        private static void AppendRow(StringBuilder output, params string[] fields)
        {
            for (var i = 0; i < fields.Length; i++)
            {
                if (i > 0) output.Append(',');
                var value = fields[i] ?? string.Empty;
                var escaped = value.Replace("\"", "\"\"");
                if (escaped.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0)
                    output.Append('"').Append(escaped).Append('"');
                else
                    output.Append(escaped);
            }
            output.Append("\r\n");
        }

        private static List<List<string>> ParseCsv(string source)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var field = new StringBuilder();
            var quoted = false;
            for (var i = 0; i < source.Length; i++)
            {
                var ch = source[i];
                if (quoted)
                {
                    if (ch == '"' && i + 1 < source.Length && source[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else if (ch == '"') quoted = false;
                    else field.Append(ch);
                    continue;
                }

                if (ch == '"' && field.Length == 0) quoted = true;
                else if (ch == ',')
                {
                    row.Add(field.ToString());
                    field.Length = 0;
                }
                else if (ch == '\n')
                {
                    row.Add(field.ToString().TrimEnd('\r'));
                    field.Length = 0;
                    if (row.Count > 1 || row[0].Length > 0) rows.Add(row);
                    row = new List<string>();
                }
                else field.Append(ch);
            }
            if (quoted) throw new FormatException("CSV field has an unclosed quote.");
            if (field.Length > 0 || row.Count > 0)
            {
                row.Add(field.ToString().TrimEnd('\r'));
                rows.Add(row);
            }
            return rows;
        }
    }
}
