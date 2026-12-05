using System;

namespace MushroomSurvival
{
    // Why a room refused a player. The host sends one of these as the disconnect reason and the joining player
    // reads it as it is, so both are the sentences shown on screen.
    public static class ConnectionRejection
    {
        public const string MatchInProgress = "이미 시작한 경기입니다.";
        public const string RoomFull = "방이 가득 찼습니다.";

        // The reason if the text is one of ours, otherwise "". Netcode also fills the disconnect reason with its own
        // technical text, which players must not see.
        public static string Known(string reason) =>
            reason == MatchInProgress || reason == RoomFull ? reason : "";
    }

    // Thrown by a session connector that was refused before the network could tell the reason itself.
    public sealed class JoinRejectedException : Exception
    {
        public string Reason { get; }

        public JoinRejectedException(string reason, Exception inner) : base(reason, inner) => Reason = reason;
    }
}
