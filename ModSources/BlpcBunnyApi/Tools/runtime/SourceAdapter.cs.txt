using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

// Resolve the receiver against tML before mapping mobile names. No package
// assembly, generator, analyzer or project file is loaded or executed.
var trees = Directory.GetFiles(args[0], "*.cs", SearchOption.AllDirectories)
    .Select(p => CSharpSyntaxTree.ParseText(File.ReadAllText(p), path:p)).ToArray();
var refs = args.Skip(1).Select(p => MetadataReference.CreateFromFile(p));
var compilation = CSharpCompilation.Create("Adapt", trees, refs,
    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
int changed = 0;
foreach (var tree in trees) {
    var root = tree.GetRoot();
    var next = new Adapter(compilation.GetSemanticModel(tree)).Visit(root);
    if (next != root && root.ToFullString() != next.ToFullString()) {
        File.WriteAllText(tree.FilePath, next.ToFullString());
        changed++;
    }
}
Console.WriteLine($"Bunny C# adapter: {changed}/{trees.Length} source files updated");

sealed class Adapter(SemanticModel model) : CSharpSyntaxRewriter
{
    const string Bridge = "global::BunnyLoader.Interop.";
    static readonly Dictionary<string,string> Fields = new() {
        ["type"]="TileType", ["wall"]="WallType", ["liquid"]="LiquidAmount",
        ["frameX"]="TileFrameX", ["frameY"]="TileFrameY"
    };
    static readonly Dictionary<string,string> Methods = new() {
        ["active"]="HasTile", ["inActive"]="IsActuated", ["nactive"]="HasUnactuatedTile",
        ["halfBrick"]="IsHalfBlock", ["actuator"]="HasActuator", ["blockType"]="BlockType",
        ["wire"]="RedWire", ["wire2"]="BlueWire", ["wire3"]="GreenWire", ["wire4"]="YellowWire",
        ["color"]="TileColor", ["wallColor"]="WallColor", ["wallFrameX"]="WallFrameX",
        ["wallFrameY"]="WallFrameY", ["liquidType"]="LiquidType", ["skipLiquid"]="SkipLiquid",
        ["checkingLiquid"]="CheckingLiquid", ["topSlope"]="TopSlope", ["bottomSlope"]="BottomSlope",
        ["leftSlope"]="LeftSlope", ["rightSlope"]="RightSlope", ["invisibleBlock"]="IsTileInvisible",
        ["invisibleWall"]="IsWallInvisible", ["fullbrightBlock"]="IsTileFullbright", ["fullbrightWall"]="IsWallFullbright"
    };
    string TypeOf(ExpressionSyntax e) => model.GetTypeInfo(e).Type?.ToDisplayString().TrimEnd('?');
    static ExpressionSyntax Expr(string code, SyntaxNode original) => ParseExpression(code).WithTriviaFrom(original);
    public override SyntaxNode VisitMemberAccessExpression(MemberAccessExpressionSyntax n) {
        string name = n.Name.Identifier.ValueText;
        if (name == "bits" && n.Expression is MemberAccessExpressionSyntax key &&
            key.Name.Identifier.ValueText == "key" && TypeOf(key.Expression) == "Terraria.Projectile")
            return Expr($"{Visit(key.Expression)}.GetGlobalProjectile<{Bridge}ShotGeneration>().Key", n);
        if (name == "readOnlyData" && TypeOf(n.Expression) == "Terraria.ObjectData.TileObjectData")
            return Expr(Bridge + "DesktopTileEvents.ReadOnly", n);
        if (!Fields.ContainsKey(name) && name != "IsNull" && name != "_beginCalled" && !name.StartsWith("Type_Slope"))
            return base.VisitMemberAccessExpression(n);
        var type = TypeOf(n.Expression);
        if (type == "Terraria.Tile") {
            if (Fields.TryGetValue(name, out var field))
                return n.WithExpression((ExpressionSyntax)Visit(n.Expression)).WithName(IdentifierName(field).WithTriviaFrom(n.Name));
            if (name.StartsWith("Type_Slope"))
                return Expr($"((int)global::Terraria.ID.BlockType.{name[5..]})", n);
        }
        if (name == "IsNull" && type is "Terraria.ObjectData.TileObjectData" or "Microsoft.Xna.Framework.Graphics.Texture2D"
            or "Terraria.Projectile" or "Terraria.Player" or "Terraria.Item" or "Terraria.NPC" or "Terraria.DataStructures.IEntitySource")
            return Expr($"({Visit(n.Expression)} is null)", n);
        if (type == "Microsoft.Xna.Framework.Graphics.SpriteBatch" && name == "_beginCalled")
            return Expr($"{Bridge}DesktopGraphics.IsDrawing({Visit(n.Expression)})", n);
        return base.VisitMemberAccessExpression(n);
    }
    public override SyntaxNode VisitInvocationExpression(InvocationExpressionSyntax n) {
        var result = (InvocationExpressionSyntax)base.VisitInvocationExpression(n);
        if (n.Expression is not MemberAccessExpressionSyntax m) return result;
        string name = m.Name.Identifier.ValueText;
        if (!Methods.ContainsKey(name) && name is not ("GetPickaxeDamage" or "KillWall_GetItemDrops" or
            "KillTile_GetItemDrops" or "NewItem" or "Begin" or "HitWireSingle" or "TileInteractionsUse" or
            "TileInteractionsMouseOver" or "KillTile_DropItems" or "UpdateWorld_OvergroundTile")) return result;
        var type = TypeOf(m.Expression);
        var a = result.ArgumentList.Arguments;
        string obj = ((MemberAccessExpressionSyntax)result.Expression).Expression.ToString();
        if (type == "Terraria.Tile" && Methods.TryGetValue(name, out var prop)) {
            if (a.Count == 0) return Expr(name == "blockType" ? $"((int){obj}.{prop})" : $"{obj}.{prop}", n);
            if (a.Count == 1 && name != "blockType" && n.Parent is ExpressionStatementSyntax)
                return Expr($"{Bridge}DesktopTiles.Writable({obj}).{prop} = {a[0]}", n);
        }
        if (type == "Terraria.Wiring" && name == "HitWireSingle" && a.Count == 2)
            return Expr($"{Bridge}DesktopTileEvents.HitWireSingle({a})", n);
        if (type == "Terraria.Player" && name is "TileInteractionsUse" or "TileInteractionsMouseOver" && a.Count == 2)
            return Expr($"{Bridge}DesktopTileEvents.{name}({obj}, {a})", n);
        if (type == "Terraria.WorldGen" && name is "KillTile_DropItems" or "UpdateWorld_OvergroundTile" && a.Count == 4)
            return Expr($"{Bridge}DesktopTileEvents.{name}(null, {a})", n);
        if (type == "Terraria.Player" && name == "GetPickaxeDamage" && a.Count == 5)
            return Expr($"{Bridge}DesktopMining.GetPickaxeDamage({obj}, {a})", n);
        if (type == "Terraria.WorldGen" && name == "KillWall_GetItemDrops" && a.Count == 1)
            return Expr($"{Bridge}DesktopMining.WallDrops(null, {a})", n);
        if (type == "Terraria.WorldGen" && name == "KillTile_GetItemDrops" && a.Count == 9 &&
            a[7].RefKindKeyword.IsKind(SyntaxKind.OutKeyword) && a[7].Expression.ToString() == "_")
            return Expr($"{Bridge}DesktopMining.TileDrops(null, {a.RemoveAt(7)})", n);
        if (type == "Terraria.Item" && name == "NewItem" && a.Count > 0 &&
            a.Last().Expression is DefaultExpressionSyntax def && def.Type.ToString().EndsWith("Item.NewItemModifier"))
            return result.WithArgumentList(result.ArgumentList.WithArguments(a.RemoveAt(a.Count-1)));
        if (type == "Microsoft.Xna.Framework.Graphics.SpriteBatch" && name == "Begin" && a.Count == 8 &&
            a[7].Expression.IsKind(SyntaxKind.TrueLiteralExpression)) {
            if (n.ArgumentList.Arguments[6].Expression is MemberAccessExpressionSyntax mat &&
                mat.Name.Identifier.ValueText == "Transform" && TypeOf(mat.Expression) == "Terraria.Main")
                a = a.Replace(a[6], a[6].WithExpression(ParseExpression("global::Terraria.Main.GameViewMatrix.TransformationMatrix")));
            return result.WithArgumentList(result.ArgumentList.WithArguments(a.RemoveAt(7)));
        }
        return result;
    }
    public override SyntaxNode VisitMethodDeclaration(MethodDeclarationSyntax n) {
        var result = (MethodDeclarationSyntax)base.VisitMethodDeclaration(n);
        var ps = result.ParameterList.Parameters;
        if (ps.Count == 0) return result;
        if (n.Identifier.ValueText == "RandomUpdate" && n.Modifiers.Any(SyntaxKind.OverrideKeyword) &&
            ps.Count == 3 && ps[2].Type?.ToString() == "bool" &&
            model.GetDeclaredSymbol(n)?.ContainingType.BaseType?.ToDisplayString() == "Terraria.ModLoader.ModTile") {
            string flag = ps[2].Identifier.ValueText;
            string y = ps[1].Identifier.Text;
            var reads = result.DescendantNodes().OfType<IdentifierNameSyntax>().Where(x => x.Identifier.ValueText == flag).ToArray();
            result = result.ReplaceNodes(reads, (old, _) => Expr($"({y} >= global::Terraria.Main.worldSurface)", old));
            return result.WithParameterList(result.ParameterList.WithParameters(result.ParameterList.Parameters.RemoveAt(2)));
        }
        if (n.Identifier.ValueText == "PreDrawInWorld" && n.Modifiers.Any(SyntaxKind.OverrideKeyword) &&
            ps[0].Type?.ToString() == "WorldItem" && ps.Count == 7 &&
            !n.DescendantNodes().OfType<IdentifierNameSyntax>().Any(id => id.Identifier.ValueText == ps[0].Identifier.ValueText &&
                !(id.Parent is MemberAccessExpressionSyntax access && access.Name == id)))
            return result.WithParameterList(result.ParameterList.WithParameters(ps.RemoveAt(0)));
        if (ps.Count != 6 || ps[0].Type?.ToString().EndsWith("On_Player.orig_PickTile") != true ||
            ps[5].Type?.ToString() != "int") return result;
        string last = ps[5].Identifier.ValueText;
        var uses = result.DescendantNodes().OfType<IdentifierNameSyntax>().Where(x => x.Identifier.ValueText == last).ToArray();
        if (uses.Any(x => x.Parent is not ArgumentSyntax arg || arg.Parent is not ArgumentListSyntax list ||
            list.Arguments.Count != 5 || list.Arguments.Last() != arg || list.Parent is not InvocationExpressionSyntax call ||
            call.Expression.ToString() != ps[0].Identifier.ValueText)) return result;
        result = result.ReplaceNodes(uses.Select(u => (ArgumentListSyntax)u.Parent.Parent),
            (old, updated) => updated.WithArguments(updated.Arguments.RemoveAt(4)));
        return result.WithParameterList(result.ParameterList.WithParameters(result.ParameterList.Parameters.RemoveAt(5)));
    }
}
