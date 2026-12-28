using System.Collections.Generic;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed partial class Converter
{
    private bool RewriteByRef(MethodBody body, Instruction ins)
    {
        // Some generated hooks take the address of an argument that is already
        // ref T. A direct parameterless struct call needs T&, never T&&.
        if (ins.OpCode.Code is not (Code.Ldarga or Code.Ldarga_S) ||
            ins.Operand is not ParameterDefinition { ParameterType: ByReferenceType address } ||
            ins.Previous?.OpCode.OpCodeType == OpCodeType.Prefix ||
            ins.Next?.OpCode != OpCodes.Call || ins.Next.Operand is not MethodReference target ||
            !target.HasThis || target.HasParameters || target.HasGenericParameters || target.Name == ".ctor" ||
            target.DeclaringType.FullName != address.ElementType.FullName ||
            !mapped.TryGetValue(target.DeclaringType.FullName, out var type) || !type.IsValueType ||
            !IsSoundExpression(body, new HashSet<Instruction> { ins.Next })) return false;

        ins.OpCode = OpCodes.Ldarg;
        return true;
    }
}
