using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using HarmonyLib;
using Nickel;

namespace Shockah.Shared;

internal sealed class BatchedHarmony(Harmony harmony) : IHarmony
{
	private struct BatchPatchInfo
	{
		public readonly List<HarmonyMethod> Prefixes = [];
		public readonly List<HarmonyMethod> Postfixes = [];
		public readonly List<HarmonyMethod> Transpilers = [];
		public readonly List<HarmonyMethod> Finalizers = [];

		public BatchPatchInfo()
		{
		}
	}
	
	private static readonly Lazy<Func<MethodBase, PatchInfo?>> GetPatchInfo = new(() =>
	{
		var dynamicMethod = new DynamicMethod("GetPatchInfo", typeof(PatchInfo), [typeof(MethodBase)]);
		var il = dynamicMethod.GetILGenerator();

		var harmonySharedStateType = typeof(Harmony).Assembly.GetType("HarmonyLib.HarmonySharedState")!;
		
		var getPatchInfoMethod = AccessTools.DeclaredMethod(harmonySharedStateType, "GetPatchInfo");

		il.Emit(OpCodes.Ldarg_0);
		il.Emit(OpCodes.Call, getPatchInfoMethod);
		il.Emit(OpCodes.Ret);
		
		return dynamicMethod.CreateDelegate<Func<MethodBase, PatchInfo>>();
	});
	private static readonly Lazy<Action<MethodBase, MethodInfo, PatchInfo?>> UpdatePatchInfo = new(() =>
	{
		var dynamicMethod = new DynamicMethod("UpdatePatchInfo", typeof(void), [typeof(MethodBase), typeof(MethodInfo), typeof(PatchInfo)]);
		var il = dynamicMethod.GetILGenerator();

		var harmonySharedStateType = typeof(Harmony).Assembly.GetType("HarmonyLib.HarmonySharedState")!;
		
		var updatePatchInfoMethod = AccessTools.DeclaredMethod(harmonySharedStateType, "UpdatePatchInfo");

		il.Emit(OpCodes.Ldarg_0);
		il.Emit(OpCodes.Ldarg_1);
		il.Emit(OpCodes.Ldarg_2);
		il.Emit(OpCodes.Call, updatePatchInfoMethod);
		il.Emit(OpCodes.Ret);
		
		return dynamicMethod.CreateDelegate<Action<MethodBase, MethodInfo, PatchInfo?>>();
	});
	private static readonly Lazy<Func<MethodBase, PatchInfo, MethodInfo?>> UpdateWrapper = new(() =>
	{
		var dynamicMethod = new DynamicMethod("UpdateWrapper", typeof(MethodInfo), [typeof(MethodBase), typeof(PatchInfo)]);
		var il = dynamicMethod.GetILGenerator();

		var patchFunctionsType = typeof(Harmony).Assembly.GetType("HarmonyLib.PatchFunctions")!;
		
		var updateWrapperMethod = AccessTools.DeclaredMethod(patchFunctionsType, "UpdateWrapper");

		il.Emit(OpCodes.Ldarg_0);
		il.Emit(OpCodes.Ldarg_1);
		il.Emit(OpCodes.Call, updateWrapperMethod);
		il.Emit(OpCodes.Ret);
		
		return dynamicMethod.CreateDelegate<Func<MethodBase, PatchInfo, MethodInfo?>>();
	});
	private static readonly Lazy<Func<string, HarmonyMethod[], Patch[], Patch[]>> Add = new(() =>
	{
		var dynamicMethod = new DynamicMethod("UpdateWrapper", typeof(Patch[]), [typeof(string), typeof(HarmonyMethod[]), typeof(Patch[])]);
		var il = dynamicMethod.GetILGenerator();
		
		var addMethod = AccessTools.DeclaredMethod(typeof(PatchInfo), "Add");

		il.Emit(OpCodes.Ldarg_0);
		il.Emit(OpCodes.Ldarg_1);
		il.Emit(OpCodes.Ldarg_2);
		il.Emit(OpCodes.Call, addMethod);
		il.Emit(OpCodes.Ret);
		
		return dynamicMethod.CreateDelegate<Func<string, HarmonyMethod[], Patch[], Patch[]>>();
	});
	private static readonly Lazy<Func<object>> GetLocker = new(() => AccessTools.DeclaredField(typeof(PatchProcessor), "locker").EmitStaticGetter<object>());
	
	private readonly Dictionary<MethodBase, BatchPatchInfo> Patches = [];
	
	public string Id
		=> harmony.Id;

	public void ApplyBatch()
	{
		lock (GetLocker.Value())
		{
			foreach (var kvp in Patches)
			{
				var patchInfo = GetPatchInfo.Value(kvp.Key) ?? new();
				patchInfo.prefixes = Add.Value(harmony.Id, kvp.Value.Prefixes.ToArray(), patchInfo.prefixes);
				patchInfo.postfixes = Add.Value(harmony.Id, kvp.Value.Postfixes.ToArray(), patchInfo.postfixes);
				patchInfo.transpilers = Add.Value(harmony.Id, kvp.Value.Transpilers.ToArray(), patchInfo.transpilers);
				patchInfo.finalizers = Add.Value(harmony.Id, kvp.Value.Finalizers.ToArray(), patchInfo.finalizers);
				var replacement = UpdateWrapper.Value(kvp.Key, patchInfo)!;
				UpdatePatchInfo.Value(kvp.Key, replacement, patchInfo);
			}
		}
		Patches.Clear();
	}
	
	public void Patch(MethodBase original, HarmonyMethod? prefix = null, HarmonyMethod? postfix = null, HarmonyMethod? transpiler = null, HarmonyMethod? finalizer = null, string memberName = "", string sourceFilePath = "", int sourceLineNumber = 0)
	{
		if (prefix is null && postfix is null && transpiler is null && finalizer is null)
			return;
		if (!original.IsDeclaredMember())
			throw new ArgumentException($"You can only patch implemented methods/constructors. Patch the declared method {original.GetDeclaredMember().FullDescription()} instead.");

		ref var info = ref CollectionsMarshal.GetValueRefOrAddDefault(Patches, original, out var infoExists);
		if (!infoExists)
			info = new();
		
		if (prefix is not null)
			info!.Prefixes.Add(prefix);
		if (postfix is not null)
			info!.Postfixes.Add(postfix);
		if (transpiler is not null)
			info!.Transpilers.Add(transpiler);
		if (finalizer is not null)
			info!.Finalizers.Add(finalizer);
	}

	public void PatchAll(string memberName = "", string sourceFilePath = "", int sourceLineNumber = 0)
		=> throw new NotImplementedException();

	public void PatchAll(Assembly assembly, string memberName = "", string sourceFilePath = "", int sourceLineNumber = 0)
		=> throw new NotImplementedException();
}