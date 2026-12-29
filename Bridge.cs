using System;
using System.Reflection;
using System.Linq;
using HarmonyLib;
using Verse;

namespace SquishyCEBridge {
[StaticConstructorOnStartup]
public static class Bridge {
    const string Id = "ironmeasure.squishyce.bridge";
    const BindingFlags Static = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
    static FieldInfo settings, enabled;
    static readonly Harmony H = new Harmony(Id);
    static Bridge() {
        try { Melee(); } catch(Exception e) { Log.Warning("[SquishyCE] Melee skipped: " + e); }
        try { Ranged(); } catch(Exception e) { Log.Warning("[SquishyCE] Ranged skipped: " + e); }
    }
    static Type Need(string name) {
        return AccessTools.TypeByName(name) ?? throw new TypeLoadException(name);
    }
    static bool Has(MethodBase target, MethodInfo handler, bool prefix) {
        var info = Harmony.GetPatchInfo(target);
        return info != null && (prefix ? info.Prefixes : info.Postfixes).Any(x => x.PatchMethod == handler);
    }
    static void Melee() {
        var vanilla = Need("RimWorld.Verb_MeleeAttack");
        var ce = Need("CombatExtended.Verb_MeleeAttackCE");
        var hook = Need("SquishyMelee.Patch_Verb_MeleeAttack");
        var target = AccessTools.DeclaredMethod(ce,"TryCastShot",Type.EmptyTypes);
        var pre = AccessTools.DeclaredMethod(hook,"Prefix",new[]{vanilla});
        var post = AccessTools.DeclaredMethod(hook,"Postfix",new[]{vanilla,typeof(bool)});
        if (!vanilla.IsAssignableFrom(ce) || target == null || target.ReturnType != typeof(bool)
            || pre == null || post == null || !pre.IsStatic || !post.IsStatic)
            throw new MissingMethodException("Unexpected melee signatures");
        if (PatchProcessor.GetOriginalInstructions(target).Any(i => i.Calls(AccessTools.DeclaredMethod(vanilla,"TryCastShot",Type.EmptyTypes)))) {
            Log.Message("[SquishyCE] Melee uses base attack already."); return;
        }
        bool a=Has(target,pre,true), b=Has(target,post,false);
        if (!a || !b) H.Patch(target, a ? null : new HarmonyMethod(pre), b ? null : new HarmonyMethod(post));
        if(!Has(target,pre,true)||!Has(target,post,false)) throw new Exception("Hook check failed");
        Log.Message("[SquishyCE] Melee OK");
    }
    static void Ranged() {
        var type=Need("CombatExtended.HarmonyCE.Harmony_PawnRenderer_DrawEquipmentAiming");
        var target=AccessTools.DeclaredMethod(type,"RecoilCE");
        settings=Need("GunRecoil.GunRecoilMod").GetField("Settings",Static);
        enabled=settings?.FieldType.GetField("enabled",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
        var shot=AccessTools.DeclaredMethod(Need("Verse.Verb"),"TryCastNextBurstShot",Type.EmptyTypes);
        var handler=AccessTools.DeclaredMethod(Need("GunRecoil.Patch_Verb_Shot"),"Postfix");
        if(target==null || !target.IsStatic || target.ReturnType!=typeof(void) || target.GetParameters().Length!=5
            || enabled?.FieldType!=typeof(bool) || handler==null || shot==null || !Has(shot,handler,false))
            throw new MissingMethodException("No matching CE recoil or active SQUISHY shot hook");
        var prefix=typeof(Bridge).GetMethod(nameof(AllowCERecoil),Static);
        if(!Has(target,prefix,true)) H.Patch(target,new HarmonyMethod(prefix));
        if(!Has(target,prefix,true)) throw new Exception("Hook check failed");
        Log.Message("[SquishyCE] Ranged OK");
    }
    static bool AllowCERecoil() {
        object cfg=settings.GetValue(null);
        return cfg==null || !(bool)enabled.GetValue(cfg);
    }
}
}
