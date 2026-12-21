/* 一次性探针：验证 SteamApps008 里 GetAppOwner / IsSubscribedFromFamilySharing
 * 这两个槽位能不能对「任意 AppID」回答「这款是谁的」。
 *
 * 背景：IsSubscribedApp 对家人共享的游戏也返回 true，所以 2777 ≠ 自有库。
 * 如果 GetAppOwner(appId) 对共享游戏返回共享者的 accountid，就不用 Steam Web API Key 了。
 */

using System;
using System.Reflection;
using System.Runtime.InteropServices;
using SAM.API;
using SAM.API.Interfaces;

namespace OwnerProbe
{
    internal static class Program
    {
        [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
        private delegate ulong NativeOwner(IntPtr self, uint appId);

        [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
        [return: MarshalAs(UnmanagedType.I1)]
        private delegate bool NativeBool(IntPtr self, uint appId);

        private static readonly uint[] Samples =
        {
            477160, // 日志里明确写过「using preferred owner 908582135」= 共享来的
            730,    // CS2
            440,    // TF2
            570,    // Dota 2
            400,    // Portal
            620,    // Portal 2
            1091500,// Cyberpunk 2077（多半没有）
        };

        private static void Main()
        {
            var client = new Client();
            client.Initialize(0);

            object wrapper = client.SteamApps008;
            Type type = wrapper.GetType();
            var flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

            object address = type.GetField("ObjectAddress", flags).GetValue(wrapper);
            object functions = type.GetField("Functions", flags).GetValue(wrapper);
            var ownerPtr = (IntPtr)functions.GetType().GetField("GetAppOwner").GetValue(functions);
            var familyPtr = (IntPtr)functions.GetType().GetField("IsSubscribedFromFamilySharing").GetValue(functions);

            Console.WriteLine($"self=0x{((IntPtr)address).ToInt64():X8} GetAppOwner=0x{ownerPtr.ToInt64():X8} FamilySharing=0x{familyPtr.ToInt64():X8}");

            var owner = Marshal.GetDelegateForFunctionPointer<NativeOwner>(ownerPtr);
            var family = Marshal.GetDelegateForFunctionPointer<NativeBool>(familyPtr);

            foreach (uint appId in Samples)
            {
                bool subscribed;
                try
                {
                    subscribed = client.SteamApps008.IsSubscribedApp(appId);
                }
                catch (Exception ex)
                {
                    subscribed = false;
                    Console.WriteLine($"  IsSubscribedApp({appId}) 抛出 {ex.GetType().Name}");
                }

                string ownerText;
                try
                {
                    ulong value = owner((IntPtr)address, appId);
                    ownerText = value == 0 ? "0" : $"{value} (accountid {value & 0xFFFFFFFF})";
                }
                catch (Exception ex)
                {
                    ownerText = "异常 " + ex.GetType().Name;
                }

                string familyText;
                try
                {
                    familyText = family((IntPtr)address, appId).ToString();
                }
                catch (Exception ex)
                {
                    familyText = "异常 " + ex.GetType().Name;
                }

                Console.WriteLine($"app {appId,-8} subscribed={subscribed,-5} owner={ownerText,-34} familySharing={familyText}");
            }
        }
    }
}
