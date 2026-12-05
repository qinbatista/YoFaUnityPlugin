#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using YoFaUnityPlugin.YoFaGameServices;

namespace YoFaUnityPlugin
{
    [CustomEditor(typeof(YoFaGameServicesProjectConfiguration))]
    public sealed class YoFaGameServicesProjectConfigurationInspector : UnityEditor.Editor
    {
        private const float InspectorLabelWidth = 168f;
        private SerializedProperty _gameName;
        private SerializedProperty _environmentMode;
        private SerializedProperty _channelConfiguration;
        private SerializedProperty _analyticsChannel;
        private SerializedProperty _analyticsEvents;
        private SerializedProperty _inAppPurchaseChannel;
        private SerializedProperty _inAppPurchaseWalletBackend;
        private SerializedProperty _inAppPurchaseReceiverBackendId;
        private SerializedProperty _inAppPurchaseProducts;
        private SerializedProperty _adsChannel;
        private SerializedProperty _adsPlacements;
        private SerializedProperty _platforms;
        private SerializedProperty _cloudSaveChannel;
        private SerializedProperty _cloudSaveTests;
        private SerializedProperty _crashReportingChannel;
        private SerializedProperty _authenticationChannel;
        private SerializedProperty _remoteConfigChannel;
        private SerializedProperty _remoteConfigTests;
        private SerializedProperty _controlledNonFatalMessages;
        private ReorderableList _inAppPurchaseProductList;
        private ReorderableList _adsPlacementList;

        private void OnEnable()
        {
            _gameName = serializedObject.FindProperty("_gameName");
            _environmentMode = serializedObject.FindProperty("_environmentMode");
            _channelConfiguration = serializedObject.FindProperty("_channelConfiguration");
            _analyticsChannel = serializedObject.FindProperty("_analyticsChannel");
            _analyticsEvents = serializedObject.FindProperty("_analyticsEvents");
            _inAppPurchaseChannel = serializedObject.FindProperty("_inAppPurchaseChannel");
            _inAppPurchaseWalletBackend = serializedObject.FindProperty("_inAppPurchaseWalletBackend");
            _inAppPurchaseReceiverBackendId = serializedObject.FindProperty("_inAppPurchaseReceiverBackendId");
            _inAppPurchaseProducts = serializedObject.FindProperty("_inAppPurchaseProducts");
            _adsChannel = serializedObject.FindProperty("_adsChannel");
            _adsPlacements = serializedObject.FindProperty("_adsPlacements");
            _platforms = serializedObject.FindProperty("_platforms");
            _cloudSaveChannel = serializedObject.FindProperty("_cloudSaveChannel");
            _cloudSaveTests = serializedObject.FindProperty("_cloudSaveTests");
            _crashReportingChannel = serializedObject.FindProperty("_crashReportingChannel");
            _authenticationChannel = serializedObject.FindProperty("_authenticationChannel");
            _remoteConfigChannel = serializedObject.FindProperty("_remoteConfigChannel");
            _remoteConfigTests = serializedObject.FindProperty("_remoteConfigTests");
            _controlledNonFatalMessages = serializedObject.FindProperty("_controlledNonFatalMessages");
            _inAppPurchaseProductList = CreateCompactList(_inAppPurchaseProducts, "IAP Products", InitializeInAppPurchaseProduct);
            _adsPlacementList = CreateCompactList(_adsPlacements, "Ads Placements", InitializeAdsPlacement);
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            float previousLabelWidth = EditorGUIUtility.labelWidth;
            try
            {
                EditorGUIUtility.labelWidth = InspectorLabelWidth;
                DrawCommonArea();
                DrawFunctionArea();
                SynchronizeEnvironmentValues();
                if (serializedObject.ApplyModifiedProperties()) YoFaGameServicesCodeKeysGenerator.QueueGeneration();
            }
            finally
            {
                EditorGUIUtility.labelWidth = previousLabelWidth;
            }

            EditorGUILayout.Space(8f);
            if (GUILayout.Button("Validate Portable Configuration")) YoFaGameServicesProjectConfigurationEditor.CreateOrValidateFromMenu();
        }

        private void DrawCommonArea()
        {
            BeginArea("COMMON");
            EditorGUILayout.PropertyField(_gameName, new GUIContent("Game Name"));
            EditorGUILayout.PropertyField(_environmentMode, new GUIContent("Environment"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_nativeConfigurationRequired"), new GUIContent("Native Configuration Required"));
            DrawGroupLabel("CHANNEL CONFIG");
            EditorGUI.indentLevel++;
            try
            {
                SerializedProperty selectedChannel = _channelConfiguration.FindPropertyRelative("_selectedChannel");
                EditorGUILayout.PropertyField(selectedChannel, new GUIContent("Channel"));
                DrawSelectedChannelConfiguration((YoFaGameServicesConfigurationChannel)selectedChannel.enumValueIndex);
            }
            finally
            {
                EditorGUI.indentLevel--;
            }
            EndArea();
        }

        private void DrawSelectedChannelConfiguration(YoFaGameServicesConfigurationChannel channel)
        {
            switch (channel)
            {
                case YoFaGameServicesConfigurationChannel.Unity: DrawRelativeProperty(_channelConfiguration, "_unityCloudProjectId", "Cloud Project ID"); break;
                case YoFaGameServicesConfigurationChannel.AppleAppStore: DrawChannelValues("_appleAppStoreValues"); break;
                case YoFaGameServicesConfigurationChannel.GooglePlay: DrawChannelValues("_googlePlayValues"); break;
                case YoFaGameServicesConfigurationChannel.AmazonAppstore: DrawChannelValues("_amazonAppstoreValues"); break;
                case YoFaGameServicesConfigurationChannel.LevelPlay: DrawChannelValues("_levelPlayValues"); break;
                case YoFaGameServicesConfigurationChannel.Steam: DrawChannelValues("_steamValues"); break;
                case YoFaGameServicesConfigurationChannel.Custom: DrawChannelValues("_customValues"); break;
            }
        }

        private void DrawChannelValues(string propertyName)
        {
            DrawRelativeProperty(_channelConfiguration, propertyName, "Values");
        }

        private void DrawFunctionArea()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("FUNCTIONS", EditorStyles.boldLabel);
            DrawAnalytics();
            DrawAuthentication();
            DrawInAppPurchase();
            DrawAds();
            DrawCloudSave();
            DrawCrashReporting();
            DrawRemoteConfig();
        }

        private void DrawAnalytics()
        {
            BeginArea("ANALYTICS");
            EditorGUILayout.PropertyField(_analyticsChannel, new GUIContent("Channel"));
            SerializedProperty analyticsEvent = GetSingleEntry(_analyticsEvents, "Analytics event");
            if (analyticsEvent != null) EditorGUILayout.PropertyField(analyticsEvent, new GUIContent("Event Key"));
            EndArea();
        }

        private void DrawAuthentication()
        {
            BeginArea("AUTHENTICATION");
            EditorGUILayout.PropertyField(_authenticationChannel, new GUIContent("Channel"));
            EndArea();
        }

        private void DrawInAppPurchase()
        {
            BeginArea("IAP");
            EditorGUILayout.PropertyField(_inAppPurchaseChannel, new GUIContent("Channel"));
            EditorGUILayout.PropertyField(_inAppPurchaseWalletBackend, new GUIContent("Wallet Backend"));
            if (_inAppPurchaseWalletBackend.enumValueIndex == (int)YoFaGameServicesInAppPurchaseWalletBackend.ReceiverServer)
                EditorGUILayout.PropertyField(_inAppPurchaseReceiverBackendId, new GUIContent("Receiver Backend ID"));
            _inAppPurchaseProductList.DoLayoutList();
            EndArea();
        }

        private void DrawAds()
        {
            BeginArea("ADS");
            EditorGUILayout.PropertyField(_adsChannel, new GUIContent("Channel"));
            _adsPlacementList.DoLayoutList();
            EndArea();
        }

        private void DrawCloudSave()
        {
            BeginArea("CLOUD SAVE");
            EditorGUILayout.PropertyField(_cloudSaveChannel, new GUIContent("Channel"));
            SerializedProperty cloudSave = GetSingleEntry(_cloudSaveTests, "Cloud Save value");
            if (cloudSave != null)
            {
                DrawRelativeProperty(cloudSave, "_slotId", "Key");
                DrawRelativeProperty(cloudSave, "_displayName", "Name");
                DrawRelativeProperty(cloudSave, "_payload", "Payload");
            }
            EndArea();
        }

        private void DrawCrashReporting()
        {
            BeginArea("CRASH REPORTING");
            EditorGUILayout.PropertyField(_crashReportingChannel, new GUIContent("Channel"));
            SerializedProperty message = GetSingleEntry(_controlledNonFatalMessages, "Crash Reporting message");
            if (message != null) EditorGUILayout.PropertyField(message, new GUIContent("Message"));
            EndArea();
        }

        private void DrawRemoteConfig()
        {
            BeginArea("REMOTE CONFIG");
            EditorGUILayout.PropertyField(_remoteConfigChannel, new GUIContent("Channel"));
            SerializedProperty remoteConfig = GetSingleEntry(_remoteConfigTests, "Remote Config value");
            if (remoteConfig != null)
            {
                DrawGroupLabel("COMMON VALUES");
                DrawRelativeProperty(remoteConfig, "_key", "Key");
                DrawRelativeProperty(remoteConfig, "_displayName", "Name");
                DrawRelativeProperty(remoteConfig, "_defaultValue", "Default Value");
                DrawRelativeProperty(remoteConfig, "_expectedOverrideValue", "Expected Value");
                DrawRelativeProperty(remoteConfig, "_userAttributeKey", "User Attribute Key");
                DrawRelativeProperty(remoteConfig, "_appAttributeKey", "App Attribute Key");

                DrawGroupLabel("CHANNEL CONFIG");
                DrawSharedPlatformTextField("Unity Environment ID", "_remoteConfigProvider", "UnityRemoteConfig", "_remoteConfigEnvironmentId");
            }
            EndArea();
        }

        private void SynchronizeEnvironmentValues()
        {
            string environment = _environmentMode.enumValueIndex == (int)YoFaGameServicesEnvironmentMode.Debug ? "stage" : "production";
            SetSharedPlatformValue("_cloudSaveProvider", "UnityCloudSave", "_cloudSaveEnvironment", environment);
        }

        private void DrawSharedPlatformTextField(string label, string providerFieldName, string providerName, string valueFieldName)
        {
            string currentValue;
            bool hasValue;
            bool hasMixedValues;
            GetSharedPlatformValue(providerFieldName, providerName, valueFieldName, out currentValue, out hasValue, out hasMixedValues);
            if (!hasValue) return;

            EditorGUI.showMixedValue = hasMixedValues;
            EditorGUI.BeginChangeCheck();
            string updatedValue = EditorGUILayout.TextField(label, currentValue);
            if (EditorGUI.EndChangeCheck()) SetSharedPlatformValue(providerFieldName, providerName, valueFieldName, updatedValue);
            EditorGUI.showMixedValue = false;
        }

        private void GetSharedPlatformValue(string providerFieldName, string providerName, string valueFieldName, out string value, out bool hasValue, out bool hasMixedValues)
        {
            value = string.Empty;
            hasValue = false;
            hasMixedValues = false;
            if (_platforms == null || !_platforms.isArray) return;

            for (int index = 0; index < _platforms.arraySize; index++)
            {
                SerializedProperty platform = _platforms.GetArrayElementAtIndex(index);
                SerializedProperty provider = platform.FindPropertyRelative(providerFieldName);
                SerializedProperty channelValue = platform.FindPropertyRelative(valueFieldName);
                if (provider == null || channelValue == null || !string.Equals(provider.stringValue, providerName, StringComparison.Ordinal)) continue;
                if (!hasValue)
                {
                    value = channelValue.stringValue;
                    hasValue = true;
                    continue;
                }

                if (!string.Equals(value, channelValue.stringValue, StringComparison.Ordinal)) hasMixedValues = true;
            }
        }

        private void SetSharedPlatformValue(string providerFieldName, string providerName, string valueFieldName, string value)
        {
            if (_platforms == null || !_platforms.isArray) return;
            for (int index = 0; index < _platforms.arraySize; index++)
            {
                SerializedProperty platform = _platforms.GetArrayElementAtIndex(index);
                SerializedProperty provider = platform.FindPropertyRelative(providerFieldName);
                SerializedProperty channelValue = platform.FindPropertyRelative(valueFieldName);
                if (provider == null || channelValue == null || !string.Equals(provider.stringValue, providerName, StringComparison.Ordinal)) continue;
                channelValue.stringValue = value;
            }
        }

        private static SerializedProperty GetSingleEntry(SerializedProperty collection, string label)
        {
            if (collection != null && collection.isArray && collection.arraySize > 0) return collection.GetArrayElementAtIndex(0);
            EditorGUILayout.HelpBox(label + " is missing.", MessageType.Error);
            return null;
        }

        private static ReorderableList CreateCompactList(SerializedProperty collection, string label, Action<SerializedProperty> initializeElement)
        {
            ReorderableList list = new ReorderableList(collection.serializedObject, collection, true, true, false, false);
            list.headerHeight = EditorGUIUtility.singleLineHeight + 4f;
            list.footerHeight = 0f;
            list.drawHeaderCallback = position => DrawCompactListHeader(position, list, collection, label, initializeElement);
            list.drawElementCallback = (position, index, isActive, isFocused) => DrawCompactListElement(position, collection, index);
            list.elementHeightCallback = index => GetCompactListElementHeight(collection, index);
            list.drawNoneElementCallback = position => { };
            return list;
        }

        private static void DrawCompactListHeader(Rect position, ReorderableList list, SerializedProperty collection, string label, Action<SerializedProperty> initializeElement)
        {
            const float buttonWidth = 24f;
            position.y += 2f;
            position.height = EditorGUIUtility.singleLineHeight;
            Rect removeRect = new Rect(position.xMax - buttonWidth, position.y, buttonWidth, position.height);
            Rect addRect = new Rect(removeRect.x - buttonWidth, position.y, buttonWidth, position.height);
            Rect labelRect = new Rect(position.x, position.y, addRect.x - position.x - 4f, position.height);
            EditorGUI.LabelField(labelRect, label + " (" + collection.arraySize + ")", EditorStyles.boldLabel);
            if (GUI.Button(addRect, new GUIContent("+", "Add " + label), EditorStyles.miniButtonLeft)) AddCompactListElement(list, collection, initializeElement);
            using (new EditorGUI.DisabledScope(collection.arraySize == 0 || list.index < 0))
            {
                if (GUI.Button(removeRect, new GUIContent("−", "Remove selected item"), EditorStyles.miniButtonRight)) RemoveCompactListElement(list, collection);
            }
        }

        private static void DrawCompactListElement(Rect position, SerializedProperty collection, int index)
        {
            if (index < 0 || index >= collection.arraySize) return;
            SerializedProperty element = collection.GetArrayElementAtIndex(index);
            Rect fieldRect = new Rect(position.x + 2f, position.y + 2f, position.width - 4f, EditorGUI.GetPropertyHeight(element, true));
            EditorGUI.PropertyField(fieldRect, element, new GUIContent("Item " + (index + 1)), true);
        }

        private static float GetCompactListElementHeight(SerializedProperty collection, int index)
        {
            if (index < 0 || index >= collection.arraySize) return EditorGUIUtility.singleLineHeight;
            return EditorGUI.GetPropertyHeight(collection.GetArrayElementAtIndex(index), true) + 4f;
        }

        private static void AddCompactListElement(ReorderableList list, SerializedProperty collection, Action<SerializedProperty> initializeElement)
        {
            int index = collection.arraySize;
            collection.arraySize++;
            SerializedProperty element = collection.GetArrayElementAtIndex(index);
            initializeElement(element);
            element.isExpanded = true;
            list.index = index;
        }

        private static void RemoveCompactListElement(ReorderableList list, SerializedProperty collection)
        {
            int index = Mathf.Clamp(list.index, 0, collection.arraySize - 1);
            collection.DeleteArrayElementAtIndex(index);
            list.index = collection.arraySize == 0 ? -1 : Mathf.Min(index, collection.arraySize - 1);
        }

        private static void InitializeInAppPurchaseProduct(SerializedProperty product)
        {
            SetString(product, "_displayName", string.Empty);
            SetString(product, "_description", string.Empty);
            SetString(product, "_productId", string.Empty);
            SetString(product, "_appleProductId", string.Empty);
            SetString(product, "_googlePlayProductId", string.Empty);
            SetInteger(product, "_quantity", 1);
            SetString(product, "_price", string.Empty);
            SetEnum(product, "_currency", (int)YoFaGameServicesCurrency.USD);
            SetEnum(product, "_kind", (int)YoFaGameServicesInAppPurchaseProductKind.Consumable);
        }

        private static void InitializeAdsPlacement(SerializedProperty placement)
        {
            SetString(placement, "_displayName", string.Empty);
            SetEnum(placement, "_purpose", (int)YoFaGameServicesAdPlacementPurpose.RewardedCoins);
            SetString(placement, "_placementId", string.Empty);
            SetString(placement, "_applePlacementId", string.Empty);
            SetString(placement, "_googlePlayPlacementId", string.Empty);
            SetString(placement, "_steamPlacementId", string.Empty);
            SetString(placement, "_rewardItemId", string.Empty);
            SetInteger(placement, "_rewardQuantity", 1);
            SetEnum(placement, "_format", (int)YoFaGameServicesAdFormat.Rewarded);
        }

        private static void SetString(SerializedProperty parent, string propertyName, string value)
        {
            SerializedProperty property = parent.FindPropertyRelative(propertyName);
            if (property != null) property.stringValue = value;
        }

        private static void SetInteger(SerializedProperty parent, string propertyName, int value)
        {
            SerializedProperty property = parent.FindPropertyRelative(propertyName);
            if (property != null) property.intValue = value;
        }

        private static void SetEnum(SerializedProperty parent, string propertyName, int value)
        {
            SerializedProperty property = parent.FindPropertyRelative(propertyName);
            if (property != null) property.enumValueIndex = value;
        }

        private static void DrawRelativeProperty(SerializedProperty parent, string propertyName, string label)
        {
            SerializedProperty property = parent.FindPropertyRelative(propertyName);
            if (property != null) EditorGUILayout.PropertyField(property, new GUIContent(label));
        }

        private static void DrawGroupLabel(string label)
        {
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
        }

        private static void BeginArea(string title)
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            EditorGUILayout.Space(2f);
        }

        // code-gate: semantic-boundary=closes the module layout group opened by BeginArea
        private static void EndArea()
        {
            EditorGUILayout.EndVertical();
        }
    }
}
#endif
