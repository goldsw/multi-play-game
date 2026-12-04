using System.Linq;

namespace MushroomSurvival
{
    // The one place that decides what the room code popup accepts: the letters and digits of a session join code,
    // letters in upper case.
    public static class RoomCodeInputRule
    {
        public const string Title = "방 코드를 입력해주세요.";
        public const string Placeholder = "영문·숫자 코드를 입력하세요.";
        // 0 means no limit.
        public static readonly int MaxLength = 0;

        // The character as it goes into the code, or '\0' when it is refused.
        public static char Filter(char character) =>
            character >= '0' && character <= '9' || character >= 'A' && character <= 'Z' ? character
            : character >= 'a' && character <= 'z' ? (char)(character - 'a' + 'A')
            : '\0';

        public static string Normalize(string text) =>
            new string((text ?? string.Empty).Select(Filter).Where(character => character != '\0').ToArray());
    }
}
