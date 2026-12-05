using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace YoFaUnityPlugin.YoFaGameServices
{
    /// <summary>
    /// Public client identifiers belong here. Private server credentials never belong in a Unity build.
    /// </summary>
    public sealed class ProviderSettings
    {
        private readonly IReadOnlyDictionary<string, string> _values;

        public static ProviderSettings Empty { get; } = new ProviderSettings(new Dictionary<string, string>());

        public IReadOnlyDictionary<string, string> Values => _values;

        public ProviderSettings(IDictionary<string, string> values)
        {
            _values = new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(values));
        }

        public static ProviderSettings From(params KeyValuePair<string, string>[] values)
        {
            Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> value in values) dictionary[value.Key] = value.Value;
            return new ProviderSettings(dictionary);
        }

        public bool TryGetValue(string key, out string value)
        {
            return _values.TryGetValue(key, out value);
        }

        public ServiceResult ValidateRequired(params string[] keys)
        {
            foreach (string key in keys)
            {
                string value;
                if (!_values.TryGetValue(key, out value) || string.IsNullOrWhiteSpace(value) || string.Equals(value, "UPDATE_ME", StringComparison.Ordinal))
                {
                    return ServiceResult.Failure(ServiceError.Configuration, "Required public setting '" + key + "' is missing or still UPDATE_ME.");
                }
            }

            return ServiceResult.Success();
        }
    }

    public struct ProviderTarget<TProvider> : IEquatable<ProviderTarget<TProvider>> where TProvider : struct
    {
        public ServicePlatform Platform { get; }
        public TProvider Provider { get; }

        public ProviderTarget(ServicePlatform platform, TProvider provider)
        {
            Platform = platform;
            Provider = provider;
        }

        public bool Equals(ProviderTarget<TProvider> other)
        {
            return Platform == other.Platform && EqualityComparer<TProvider>.Default.Equals(Provider, other.Provider);
        }

        public override bool Equals(object obj)
        {
            return obj is ProviderTarget<TProvider> && Equals((ProviderTarget<TProvider>)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return ((int)Platform * 397) ^ EqualityComparer<TProvider>.Default.GetHashCode(Provider);
            }
        }
    }
}
