using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace YoFaUnityPlugin.YoFaGameServices
{
    public interface IYoFaGameServicesProviderRegistrar
    {
        void RegisterProviders();
    }

    /// <summary>
    /// Provider assemblies register factories only. SDK initialization is deferred until a selected service initializes.
    /// </summary>
    public static class ProviderRegistryBootstrap
    {
        private static readonly HashSet<Type> RegisteredRegistrarTypes = new HashSet<Type>();

        public static void EnsureRegistered()
        {
#if UNITY_6000_6_OR_NEWER
            foreach (Assembly assembly in UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies())
#else
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
#endif
            {
                foreach (Type type in GetLoadableTypes(assembly))
                {
                    if (type == null || type.IsAbstract || !typeof(IYoFaGameServicesProviderRegistrar).IsAssignableFrom(type)) continue;

                    lock (RegisteredRegistrarTypes)
                    {
                        if (!RegisteredRegistrarTypes.Add(type)) continue;
                    }

                    try
                    {
                        ((IYoFaGameServicesProviderRegistrar)Activator.CreateInstance(type)).RegisterProviders();
                    }
                    catch (Exception exception)
                    {
                        Debug.LogError("YoFaGameServices could not register provider factory " + type.FullName + ": " + exception.Message);
                    }
                }
            }
        }

        private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                return exception.Types.Where(type => type != null);
            }
        }
    }

    public sealed class ProviderRegistry<TProvider, TService> where TProvider : struct where TService : class
    {
        private readonly Dictionary<TProvider, Func<TService>> _factories = new Dictionary<TProvider, Func<TService>>();

        public void Register(TProvider provider, Func<TService> factory)
        {
            _factories[provider] = factory;
        }

        public bool TryCreate(TProvider provider, out TService service)
        {
            Func<TService> factory;
            if (_factories.TryGetValue(provider, out factory))
            {
                service = factory();
                return service != null;
            }

            service = null;
            return false;
        }
    }
}
