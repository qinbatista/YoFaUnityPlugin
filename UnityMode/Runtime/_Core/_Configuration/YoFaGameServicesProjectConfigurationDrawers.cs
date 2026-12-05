#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace YoFaUnityPlugin
{
    [CustomPropertyDrawer(typeof(YoFaGameServicesChannelValueConfiguration))]
    public sealed class YoFaGameServicesChannelValueConfigurationDrawer : PropertyDrawer
    {
        private const float FieldSpacing = 4f;
        private const float KeyWidthRatio = 0.4f;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return EditorGUIUtility.singleLineHeight;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            SerializedProperty key = property.FindPropertyRelative("_key");
            SerializedProperty value = property.FindPropertyRelative("_value");
            float keyWidth = (position.width - FieldSpacing) * KeyWidthRatio;
            Rect keyRect = new Rect(position.x, position.y, keyWidth, position.height);
            Rect valueRect = new Rect(keyRect.xMax + FieldSpacing, position.y, position.width - keyWidth - FieldSpacing, position.height);
            EditorGUI.PropertyField(keyRect, key, GUIContent.none);
            EditorGUI.PropertyField(valueRect, value, GUIContent.none);
            EditorGUI.EndProperty();
        }
    }

    internal static class YoFaGameServicesListItemDrawerLayout
    {
        private const float GroupSpacing = 5f;

        public static float GetHeight(bool isExpanded, int commonFieldCount, int channelFieldCount)
        {
            float lineHeight = EditorGUIUtility.singleLineHeight;
            if (!isExpanded) return lineHeight;

            float spacing = EditorGUIUtility.standardVerticalSpacing;
            float height = lineHeight;
            height += spacing + lineHeight;
            height += commonFieldCount * (spacing + lineHeight);
            if (channelFieldCount > 0)
            {
                height += GroupSpacing + lineHeight;
                height += channelFieldCount * (spacing + lineHeight);
            }

            return height;
        }

        public static void DrawFoldout(Rect position, SerializedProperty property, GUIContent label, string primaryNameField, string fallbackNameField, out float cursorY)
        {
            Rect headerRect = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            string itemName = GetStringValue(property, primaryNameField);
            if (string.IsNullOrWhiteSpace(itemName)) itemName = GetStringValue(property, fallbackNameField);
            GUIContent itemLabel = string.IsNullOrWhiteSpace(itemName) ? label : new GUIContent(itemName);
            property.isExpanded = EditorGUI.Foldout(headerRect, property.isExpanded, itemLabel, true);
            cursorY = headerRect.yMax;
        }

        public static void DrawGroup(Rect position, ref float cursorY, string label, bool firstGroup)
        {
            cursorY += firstGroup ? EditorGUIUtility.standardVerticalSpacing : GroupSpacing;
            Rect labelRect = new Rect(position.x, cursorY, position.width, EditorGUIUtility.singleLineHeight);
            EditorGUI.LabelField(labelRect, label, EditorStyles.miniBoldLabel);
            cursorY = labelRect.yMax;
        }

        public static void DrawProperty(Rect position, ref float cursorY, SerializedProperty parent, string propertyName, string label)
        {
            SerializedProperty child = parent.FindPropertyRelative(propertyName);
            if (child == null) return;
            cursorY += EditorGUIUtility.standardVerticalSpacing;
            Rect fieldRect = new Rect(position.x, cursorY, position.width, EditorGUIUtility.singleLineHeight);
            EditorGUI.PropertyField(fieldRect, child, new GUIContent(label));
            cursorY = fieldRect.yMax;
        }

        public static bool UsesUnityChannel(SerializedProperty property, string channelPropertyName)
        {
            SerializedProperty channel = property.serializedObject.FindProperty(channelPropertyName);
            return channel != null && channel.enumValueIndex == (int)YoFaGameServicesChannel.Unity;
        }

        private static string GetStringValue(SerializedProperty property, string propertyName)
        {
            SerializedProperty value = property.FindPropertyRelative(propertyName);
            return value == null ? string.Empty : value.stringValue;
        }
    }

    [CustomPropertyDrawer(typeof(YoFaGameServicesInAppPurchaseProductConfiguration))]
    public sealed class YoFaGameServicesInAppPurchaseProductConfigurationDrawer : PropertyDrawer
    {
        private const int CommonFieldCount = 7;
        private const int UnityChannelFieldCount = 2;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            int channelFieldCount = YoFaGameServicesListItemDrawerLayout.UsesUnityChannel(property, "_inAppPurchaseChannel") ? UnityChannelFieldCount : 0;
            return YoFaGameServicesListItemDrawerLayout.GetHeight(property.isExpanded, CommonFieldCount, channelFieldCount);
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            float cursorY;
            YoFaGameServicesListItemDrawerLayout.DrawFoldout(position, property, label, "_displayName", "_productId", out cursorY);
            if (property.isExpanded)
            {
                EditorGUI.indentLevel++;
                YoFaGameServicesListItemDrawerLayout.DrawGroup(position, ref cursorY, "COMMON VALUES", true);
                YoFaGameServicesListItemDrawerLayout.DrawProperty(position, ref cursorY, property, "_productId", "Key");
                YoFaGameServicesListItemDrawerLayout.DrawProperty(position, ref cursorY, property, "_displayName", "Name");
                YoFaGameServicesListItemDrawerLayout.DrawProperty(position, ref cursorY, property, "_description", "Description");
                YoFaGameServicesListItemDrawerLayout.DrawProperty(position, ref cursorY, property, "_price", "Price");
                YoFaGameServicesListItemDrawerLayout.DrawProperty(position, ref cursorY, property, "_currency", "Currency");
                YoFaGameServicesListItemDrawerLayout.DrawProperty(position, ref cursorY, property, "_quantity", "Quantity");
                YoFaGameServicesListItemDrawerLayout.DrawProperty(position, ref cursorY, property, "_kind", "Type");

                if (YoFaGameServicesListItemDrawerLayout.UsesUnityChannel(property, "_inAppPurchaseChannel"))
                {
                    YoFaGameServicesListItemDrawerLayout.DrawGroup(position, ref cursorY, "CHANNEL VALUES — UNITY", false);
                    YoFaGameServicesListItemDrawerLayout.DrawProperty(position, ref cursorY, property, "_appleProductId", "Apple Product ID");
                    YoFaGameServicesListItemDrawerLayout.DrawProperty(position, ref cursorY, property, "_googlePlayProductId", "Google Play Product ID");
                }
                EditorGUI.indentLevel--;
            }
            EditorGUI.EndProperty();
        }
    }

    [CustomPropertyDrawer(typeof(YoFaGameServicesAdsPlacementConfiguration))]
    public sealed class YoFaGameServicesAdsPlacementConfigurationDrawer : PropertyDrawer
    {
        private const int CommonFieldCount = 6;
        private const int UnityChannelFieldCount = 3;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            int channelFieldCount = YoFaGameServicesListItemDrawerLayout.UsesUnityChannel(property, "_adsChannel") ? UnityChannelFieldCount : 0;
            return YoFaGameServicesListItemDrawerLayout.GetHeight(property.isExpanded, CommonFieldCount, channelFieldCount);
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            float cursorY;
            YoFaGameServicesListItemDrawerLayout.DrawFoldout(position, property, label, "_displayName", "_placementId", out cursorY);
            if (property.isExpanded)
            {
                EditorGUI.indentLevel++;
                YoFaGameServicesListItemDrawerLayout.DrawGroup(position, ref cursorY, "COMMON VALUES", true);
                YoFaGameServicesListItemDrawerLayout.DrawProperty(position, ref cursorY, property, "_placementId", "Key");
                YoFaGameServicesListItemDrawerLayout.DrawProperty(position, ref cursorY, property, "_displayName", "Name");
                YoFaGameServicesListItemDrawerLayout.DrawProperty(position, ref cursorY, property, "_purpose", "Purpose");
                YoFaGameServicesListItemDrawerLayout.DrawProperty(position, ref cursorY, property, "_format", "Format");
                YoFaGameServicesListItemDrawerLayout.DrawProperty(position, ref cursorY, property, "_rewardItemId", "Reward Key");
                YoFaGameServicesListItemDrawerLayout.DrawProperty(position, ref cursorY, property, "_rewardQuantity", "Reward Quantity");

                if (YoFaGameServicesListItemDrawerLayout.UsesUnityChannel(property, "_adsChannel"))
                {
                    YoFaGameServicesListItemDrawerLayout.DrawGroup(position, ref cursorY, "CHANNEL VALUES — UNITY", false);
                    YoFaGameServicesListItemDrawerLayout.DrawProperty(position, ref cursorY, property, "_applePlacementId", "Apple Placement ID");
                    YoFaGameServicesListItemDrawerLayout.DrawProperty(position, ref cursorY, property, "_googlePlayPlacementId", "Google Play Placement ID");
                    YoFaGameServicesListItemDrawerLayout.DrawProperty(position, ref cursorY, property, "_steamPlacementId", "Steam Placement ID");
                }
                EditorGUI.indentLevel--;
            }
            EditorGUI.EndProperty();
        }
    }
}
#endif
