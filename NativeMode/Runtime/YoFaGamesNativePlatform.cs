using System;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Scripting;
#endif

namespace YoFaGames.Native
{
    internal static class YoFaGamesNativePlatform
    {
        internal static void Dispatch(string id, string operation, string argumentsJson)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (AndroidJavaClass bridge = new AndroidJavaClass("com.yofagames.nativebridge.YoFaNativeBridge"))
            {
                if (activity == null) throw new InvalidOperationException("Unity has no current Android activity.");
                if (listener == null) listener = new Listener();
                bridge.CallStatic("dispatch", activity, id, operation, argumentsJson, listener);
            }
#elif UNITY_IOS && !UNITY_EDITOR
            YoFaNativeDispatch(id, operation, argumentsJson, callback);
#else
            YoFaGamesNative.Client.Receive(id, "placeholder", "{}", "");
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static Listener listener;

        [Preserve]
        private sealed class Listener : AndroidJavaProxy
        {
            internal Listener() : base("com.yofagames.nativebridge.YoFaNativeBridge$Listener") { }

            [Preserve]
            public void complete(string id, string status, string json, string message) =>
                YoFaGamesNative.Client.Receive(id, status, json, message);
        }
#elif UNITY_IOS && !UNITY_EDITOR
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void NativeReply(string id, string status, string json, string message);
        private static readonly NativeReply callback = Receive;

        [DllImport("__Internal", CallingConvention = CallingConvention.Cdecl)]
        private static extern void YoFaNativeDispatch(string id, string operation, string argumentsJson, NativeReply reply);

        [AOT.MonoPInvokeCallback(typeof(NativeReply))]
        private static void Receive(string id, string status, string json, string message) =>
            YoFaGamesNative.Client.Receive(id, status, json, message);
#endif
    }
}
