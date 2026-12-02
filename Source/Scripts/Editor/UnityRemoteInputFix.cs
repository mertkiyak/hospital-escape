using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace HospitalEscape.EditorTools
{
    /// <summary>
    /// Unity Remote 5 dokunuşlarını Input System'e bağlar.
    ///
    /// Unity 6000.5'te (hata UUM-155327) UnityEditor.Remote.GenericRemote, UnityEditor.CoreModule'den
    /// UnityEditor.GenericRemoteModule'e taşındı. Input System 1.20'nin UnityRemoteSupport'u onu hâlâ
    /// EditorApplication'ın assembly'sinde aradığı için mesaj işleyicisini hiç kaydedemiyor: telefonda
    /// görüntü geliyor, dokunuş gelmiyor. Bu sınıf aynı işleyiciyi doğru assembly'den kaydeder.
    /// Input System düzeltildiğinde (GenericRemote yine bulunabilir olunca) hiçbir şey yapmaz, yani
    /// dokunuşlar iki kez işlenmez; o zaman bu dosya silinebilir.
    /// </summary>
    [InitializeOnLoad]
    static class UnityRemoteInputFix
    {
        static UnityRemoteInputFix()
        {
            try { Register(); }
            catch (Exception e) { Debug.LogWarning("Unity Remote girdi düzeltmesi kurulamadı: " + e.Message); }
        }

        static void Register()
        {
            // Input System kendisi bulabiliyorsa düzeltmeye gerek yok.
            if (typeof(EditorApplication).Assembly.GetType("UnityEditor.Remote.GenericRemote") != null)
                return;

            Type remote = null;
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                remote = asm.GetType("UnityEditor.Remote.GenericRemote");
                if (remote != null) break;
            }
            var add = remote?.GetMethod("AddMessageHandler", BindingFlags.Public | BindingFlags.Static);
            if (add == null) return;

            var support = typeof(UnityEngine.InputSystem.InputSystem).Assembly
                .GetType("UnityEngine.InputSystem.UnityRemoteSupport");
            var getHandler = support?.GetMethod("GetMessageHandlerForTesting",
                BindingFlags.NonPublic | BindingFlags.Static);
            if (getHandler == null) return;

            var handler = getHandler.Invoke(null, null);
            if (handler != null)
                add.Invoke(null, new[] { handler });
        }
    }
}
