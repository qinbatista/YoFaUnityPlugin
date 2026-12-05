using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace YoFaUnityPlugin.YoFaGameServices.Analytics
{
    /// <summary>Immutable caller-owned event data; provider SDK objects never enter this contract.</summary>
    public sealed class AnalyticsEventData
    {
        public string EventName { get; }
        public IReadOnlyDictionary<string, object> Parameters { get; }

        public AnalyticsEventData(string eventName, IEnumerable<KeyValuePair<string, object>> parameters = null)
        {
            if (string.IsNullOrWhiteSpace(eventName) || eventName != eventName.Trim()) throw new ArgumentException("An exact nonempty analytics event name is required.", nameof(eventName));
            Dictionary<string, object> snapshot = new Dictionary<string, object>(StringComparer.Ordinal);
            if (parameters != null)
            {
                foreach (KeyValuePair<string, object> parameter in parameters)
                {
                    if (string.IsNullOrWhiteSpace(parameter.Key) || parameter.Key != parameter.Key.Trim()) throw new ArgumentException("Analytics parameter names must be exact nonempty strings.", nameof(parameters));
                    object value = parameter.Value;
                    if (!(value is string || value is bool || value is int || value is long || value is float || value is double)) throw new ArgumentException("Analytics parameters support only nonnull string, bool, int, long, float and double values.", nameof(parameters));
                    if (value is float single && (float.IsNaN(single) || float.IsInfinity(single))) throw new ArgumentException("Analytics numeric parameters must be finite.", nameof(parameters));
                    if (value is double number && (double.IsNaN(number) || double.IsInfinity(number))) throw new ArgumentException("Analytics numeric parameters must be finite.", nameof(parameters));
                    if (snapshot.ContainsKey(parameter.Key)) throw new ArgumentException("Analytics parameter names must be unique.", nameof(parameters));
                    snapshot.Add(parameter.Key, value);
                }
            }
            EventName = eventName;
            Parameters = new ReadOnlyDictionary<string, object>(snapshot);
        }
    }
}
