using System;
using System.Reflection;

namespace DeviceForge.Client.App
{
    /// <summary>
    /// Marks a static method <c>static void X(Shell shell)</c> that GameApp calls once after the shell
    /// exists. Screens and set pieces use it to register Flows.Handlers, LabHook.Create and the like
    /// from their own files, so no shared file has to change when one is added.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class AppInitAttribute : Attribute
    {
        public int Order;
        public AppInitAttribute(int order = 0) { Order = order; }
    }

    public static class AppInits
    {
        public static void RunAll(Shell shell)
        {
            var list = new System.Collections.Generic.List<(int, MethodInfo)>();
            foreach (var t in typeof(AppInits).Assembly.GetTypes())
                foreach (var m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    var a = m.GetCustomAttribute<AppInitAttribute>();
                    if (a != null) list.Add((a.Order, m));
                }
            list.Sort((x, y) => x.Item1.CompareTo(y.Item1));
            foreach (var (_, m) in list)
            {
                try { m.Invoke(null, new object[] { shell }); }
                catch (Exception e) { UnityEngine.Debug.LogException(e); }
            }
        }
    }
}
