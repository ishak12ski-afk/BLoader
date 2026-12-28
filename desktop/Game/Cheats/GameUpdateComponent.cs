using System;
using System.Reflection;
using System.Reflection.Emit;

internal sealed class GameUpdateComponent : IDisposable
{
    private readonly object components;
    private readonly object component;
    private readonly MethodInfo remove;

    internal GameUpdateComponent(object game, Action update)
    {
        Type gameType = game.GetType();
        while (gameType != null && gameType.FullName != "Microsoft.Xna.Framework.Game")
            gameType = gameType.BaseType;
        if (gameType == null)
            throw new InvalidOperationException("Не найден игровой цикл XNA.");

        Assembly xna = gameType.Assembly;
        Type baseType = xna.GetType("Microsoft.Xna.Framework.GameComponent", true);
        MethodInfo baseUpdate = baseType.GetMethod("Update");
        Type gameTime = baseUpdate.GetParameters()[0].ParameterType;
        var assembly = AppDomain.CurrentDomain.DefineDynamicAssembly(
            new AssemblyName("BLPC.GameUpdateComponent"), AssemblyBuilderAccess.Run);
        var type = assembly.DefineDynamicModule("GameUpdate").DefineType("BLPC.UpdateComponent",
            TypeAttributes.Public | TypeAttributes.Sealed, baseType);
        var callback = type.DefineField("callback", typeof(Action), FieldAttributes.Private);
        var ctor = type.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard,
            new[] { gameType, typeof(Action) });
        ILGenerator il = ctor.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Call, baseType.GetConstructor(new[] { gameType }));
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldarg_2);
        il.Emit(OpCodes.Stfld, callback);
        il.Emit(OpCodes.Ret);

        var method = type.DefineMethod("Update", MethodAttributes.Public | MethodAttributes.Virtual,
            typeof(void), new[] { gameTime });
        il = method.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldfld, callback);
        il.Emit(OpCodes.Callvirt, typeof(Action).GetMethod("Invoke"));
        il.Emit(OpCodes.Ret);
        type.DefineMethodOverride(method, baseUpdate);

        components = gameType.GetProperty("Components").GetValue(game, null);
        Type componentInterface = xna.GetType("Microsoft.Xna.Framework.IGameComponent", true);
        remove = components.GetType().GetMethod("Remove", new[] { componentInterface });
        component = Activator.CreateInstance(type.CreateType(), game, update);
        components.GetType().GetMethod("Add", new[] { componentInterface }).Invoke(components, new[] { component });
    }

    public void Dispose()
    {
        remove.Invoke(components, new[] { component });
        ((IDisposable)component).Dispose();
    }
}
