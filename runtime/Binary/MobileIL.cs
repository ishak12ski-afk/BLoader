using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed partial class Converter
{
    private void NormalizeMobileIL(MethodBody body)
    {
        var code = body.Instructions;
        if (code.Count == 0) return;
        // Mobile post-processing can leave a run of unreachable padding after
        // a return. The CLR rejects a possible fall-through at the end of IL.
        if (!body.HasExceptionHandlers && code[^1].OpCode == OpCodes.Nop) {
            var last = code.LastOrDefault(i => i.OpCode != OpCodes.Nop);
            if (last?.OpCode == OpCodes.Ret && !code.Any(i =>
                i.Operand is Instruction t && t.Offset > last.Offset ||
                i.Operand is Instruction[] ts && ts.Any(t => t.Offset > last.Offset))) {
                while (code[^1] != last) code.RemoveAt(code.Count - 1);
                rewrites++;
            }
        }
        // Close a leaked generic out-parameter local from its actual call site.
        // A !1 in a non-generic method is invalid even if the call itself is valid.
        if (!body.Method.DeclaringType.HasGenericParameters && !body.Method.HasGenericParameters) {
            foreach (var v in body.Variables.Where(v => v.VariableType is GenericParameter)) {
                var types = code.Where(i => i.Operand == v && i.OpCode.Code is Code.Ldloca or Code.Ldloca_S &&
                    i.Next?.OpCode.Code is Code.Call or Code.Callvirt).Select(i => (MethodReference)i.Next.Operand)
                    .Where(m => m.HasParameters && m.Parameters[^1].ParameterType is ByReferenceType br &&
                        br.ElementType is GenericParameter p && p.FullName == v.VariableType.FullName)
                    .Select(m => CloseType(v.VariableType, m)).Where(t => t != null && !t.ContainsGenericParameter)
                    .DistinctBy(t => t.FullName).ToArray();
                if (types.Length == 1) { v.VariableType = types[0]; rewrites++; }
                else errors.Add("Unbound local in " + body.Method.FullName);
            }
        }
        // A return from try or catch must leave the protected region first.
        // Preserve branch targets by changing each ret in place.
        if (!body.HasExceptionHandlers) return;
        bool Within(Instruction at, Instruction start, Instruction end) =>
            start != null && at.Offset >= start.Offset && (end == null || at.Offset < end.Offset);
        var exits = code.Where(i => i.OpCode == OpCodes.Ret && body.ExceptionHandlers.Any(h =>
            Within(i, h.TryStart, h.TryEnd) || h.HandlerType == ExceptionHandlerType.Catch &&
            Within(i, h.HandlerStart, h.HandlerEnd))).ToArray();
        if (exits.Length == 0) return;
        var il = body.GetILProcessor();
        VariableDefinition result = null;
        if (body.Method.ReturnType.MetadataType != MetadataType.Void) {
            result = new VariableDefinition(body.Method.ReturnType);
            body.Variables.Add(result);
        }
        var epilogue = result == null ? il.Create(OpCodes.Ret) : il.Create(OpCodes.Ldloc, result);
        il.Append(epilogue);
        if (result != null) il.Emit(OpCodes.Ret);
        foreach (var handler in body.ExceptionHandlers) {
            handler.TryEnd ??= epilogue;
            handler.HandlerEnd ??= epilogue;
        }
        foreach (var exit in exits) {
            if (result == null) { exit.OpCode = OpCodes.Leave; exit.Operand = epilogue; }
            else {
                exit.OpCode = OpCodes.Stloc;
                exit.Operand = result;
                il.InsertAfter(exit, il.Create(OpCodes.Leave, epilogue));
            }
            rewrites++;
        }
    }
}
