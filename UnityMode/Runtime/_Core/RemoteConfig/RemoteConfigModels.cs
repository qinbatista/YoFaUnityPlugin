using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;

namespace YoFaUnityPlugin.YoFaGameServices.RemoteConfig
{
    public enum RemoteConfigOrigin
    {
        Default,
        Cached,
        Remote,
        Fake
    }

    public sealed class RemoteConfigFetchContext
    {
        private static readonly IReadOnlyDictionary<string, object> EmptyAttributes = new ReadOnlyDictionary<string, object>(new Dictionary<string, object>());

        public static RemoteConfigFetchContext Empty { get; } = new RemoteConfigFetchContext();
        public IReadOnlyDictionary<string, object> UserAttributes { get; }
        public IReadOnlyDictionary<string, object> AppAttributes { get; }

        public RemoteConfigFetchContext(IReadOnlyDictionary<string, object> userAttributes = null, IReadOnlyDictionary<string, object> appAttributes = null)
        {
            UserAttributes = CopyAttributes(userAttributes);
            AppAttributes = CopyAttributes(appAttributes);
        }

        public Dictionary<string, object> CopyUserAttributes()
        {
            return new Dictionary<string, object>(UserAttributes);
        }

        public Dictionary<string, object> CopyAppAttributes()
        {
            return new Dictionary<string, object>(AppAttributes);
        }

        private static IReadOnlyDictionary<string, object> CopyAttributes(IReadOnlyDictionary<string, object> attributes)
        {
            if (attributes == null || attributes.Count == 0) return EmptyAttributes;
            return new ReadOnlyDictionary<string, object>(new Dictionary<string, object>(attributes));
        }
    }

    public sealed class RemoteConfigValue
    {
        public string StringValue { get; }
        public string JsonValue { get; }

        public RemoteConfigValue(string stringValue, string jsonValue)
        {
            StringValue = stringValue ?? "";
            JsonValue = jsonValue ?? "";
        }
    }

    public sealed class RemoteConfigFetchResult
    {
        private static readonly IReadOnlyDictionary<string, RemoteConfigValue> EmptyValues = new ReadOnlyDictionary<string, RemoteConfigValue>(new Dictionary<string, RemoteConfigValue>());

        public bool Succeeded { get; }
        public ServiceError Error { get; }
        public string Message { get; }
        public RemoteConfigOrigin Origin { get; }
        public string EnvironmentId { get; }
        public string AssignmentId { get; }
        public string ConfigAssignmentHash { get; }
        public IReadOnlyDictionary<string, RemoteConfigValue> Values { get; }

        private RemoteConfigFetchResult(bool succeeded, ServiceError error, string message, RemoteConfigOrigin origin, string environmentId, string assignmentId, string configAssignmentHash, IReadOnlyDictionary<string, RemoteConfigValue> values)
        {
            Succeeded = succeeded;
            Error = error;
            Message = message ?? "";
            Origin = origin;
            EnvironmentId = environmentId ?? "";
            AssignmentId = assignmentId ?? "";
            ConfigAssignmentHash = configAssignmentHash ?? "";
            Values = values ?? EmptyValues;
        }

        public static RemoteConfigFetchResult Success(RemoteConfigOrigin origin, string environmentId, string assignmentId, string configAssignmentHash, IReadOnlyDictionary<string, RemoteConfigValue> values, string message = "")
        {
            IReadOnlyDictionary<string, RemoteConfigValue> copiedValues = values == null ? EmptyValues : new ReadOnlyDictionary<string, RemoteConfigValue>(new Dictionary<string, RemoteConfigValue>(values));
            return new RemoteConfigFetchResult(true, ServiceError.None, message, origin, environmentId, assignmentId, configAssignmentHash, copiedValues);
        }

        public static RemoteConfigFetchResult Failure(ServiceError error, string message)
        {
            return new RemoteConfigFetchResult(false, error, message, RemoteConfigOrigin.Default, "", "", "", EmptyValues);
        }

        public bool HasKey(string key)
        {
            return !string.IsNullOrWhiteSpace(key) && Values.ContainsKey(key);
        }

        public string GetString(string key, string defaultValue = "")
        {
            RemoteConfigValue value;
            return Values.TryGetValue(key, out value) ? value.StringValue : defaultValue;
        }

        public string GetJson(string key, string defaultValue = "{}")
        {
            RemoteConfigValue value;
            return Values.TryGetValue(key, out value) && !string.IsNullOrEmpty(value.JsonValue) ? value.JsonValue : defaultValue;
        }

        public bool GetBool(string key, bool defaultValue = false)
        {
            bool value;
            return bool.TryParse(GetString(key), out value) ? value : defaultValue;
        }

        public int GetInt(string key, int defaultValue = 0)
        {
            int value;
            return int.TryParse(GetString(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : defaultValue;
        }

        public long GetLong(string key, long defaultValue = 0L)
        {
            long value;
            return long.TryParse(GetString(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : defaultValue;
        }

        public float GetFloat(string key, float defaultValue = 0f)
        {
            float value;
            return float.TryParse(GetString(key), NumberStyles.Float, CultureInfo.InvariantCulture, out value) ? value : defaultValue;
        }
    }
}
