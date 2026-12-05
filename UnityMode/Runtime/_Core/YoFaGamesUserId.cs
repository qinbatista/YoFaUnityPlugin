using System;

namespace YoFaUnityPlugin.YoFaGameServices
{
    /// <summary>One shared user ID. Auth writes it; other modules only read or receive it.</summary>
    public static class YoFaGamesUserId
    {
        public static string Value { get; private set; } = "";
        public static bool HasValue => !string.IsNullOrWhiteSpace(Value);

        public static void Set(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId)) throw new ArgumentException("A user ID is required.", nameof(userId));
            Value = userId;
        }

        public static void Clear()
        {
            Value = "";
        }
    }
}
