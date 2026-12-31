// Puts our AI into a copy of the game's Assembly-CSharp.dll, and calls to it where the game decides.
//
//   Patcher open  <game dll> <managed folder> <result>             a copy to compile against
//   Patcher patch <game dll> <managed folder> <result> <our dll>   the finished one, a single file
//
// It never writes to the game's folder. If the game has changed so much that a spot can't be found,
// it stops with an error and writes nothing.

using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

static class Patcher
{
    static ModuleDefinition game;
    static TypeDefinition hooks;

    static int Main(string[] args)
    {
        try
        {
            var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(args[2]);
            game = ModuleDefinition.ReadModule(args[1], new ReaderParameters { AssemblyResolver = resolver });
            if (game.GetType("SquadTacticsAI.Hooks") != null)
                throw new Exception("this DLL is patched already, start from the original one");

            // Only methods: making a field public changes how Unity reads the game's data.
            Method("AiActorController", "Halt", 1).IsPublic = true;
            Method("AiActorController", "IsReloading", 0).IsPublic = true;
            Method("AiActorController", "IsHalted", 0).IsPublic = true;
            Method("AiActorController", "IsMeleeCharging", 0).IsPublic = true;
            Method("AiActorController", "IsStrafingTarget", 0).IsPublic = true;
            if (args[0] == "patch")
            {
                CopyIn(ModuleDefinition.ReadModule(args[4], new ReaderParameters { AssemblyResolver = resolver }));
                Patch();
            }
            game.Write(args[3]);
            Console.WriteLine(args[0] + " OK: " + args[3]);
            return 0;
        }
        catch (Exception problem)
        {
            Console.WriteLine("FAILED: " + problem.Message);
            return 1;
        }
    }

    static void Patch()
    {
        const string ai = "AiActorController";
        FieldDefinition tag = game.GetType("PathfindingManager").Fields.First(f => f.Name == "UNDERWATER_TAG");
        if (Convert.ToInt32(tag.Constant) != 3) throw new Exception("the game tags water differently now");

        First(Method("GameManager", "Start", 0), "Started");
        First(Method(ai, "Goto", 2, "AiActorController/GotoRequest"), "BeforeGoto", "this", "seeker");
        First(Method("Pathfinding.PathfindingLink", "Apply", 1), "BeforeLink", "this");
        First(Method(ai, "Halt", 1), "BeforeHalt", "this");
        First(Method("Lua.Wrapper.WAiActorController", "Goto", 2), "BeforeOrder", "1", "&2");
        First(Method(ai, "SwitchToEffectiveWeapon", 1), "BeforeSwitch", "1");
        First(Method("Squad", "UpdateOrders", 0), "BeforeSquadOrders", "this");

        Last(Method(ai, "HideBehindCover", 0), "AfterHide", "this", "takingFireAction");
        Last(Method(ai, "GetWantsToCrouch", 0), "AfterCrouch", "this");
        Last(Method(ai, "GetWantsToProne", 0), "AfterProne", "this", "hasPath", "isInCqcZone", "targetDistance");
        Last(Method(ai, "CanLookAround", 0), "AfterLookAround", "this");
        Last(Method(ai, "UpdateSprintFlag", 0), "AfterSprint", "this", "isFleeing", "isTraversingCorner",
            "isAlert", "forceUnalertMovementSpeed");
        Last(Method(ai, "WantsToFire", 0), "AfterWantsToFire", "this", "&allowInstantReloadAction");
        Last(Method(ai, "GetSwingMagnitude", 0), "AfterSwing", "this");
        Last(Method(ai, "GetTargetAcquiredPosition", 0), "AfterAimPlace", "this");
        Last(Method("Squad", "GetFollowerPosition", 1), "AfterPlace", "this");
        // It's there twice, for a soldier and for a place. The one for a place.
        Last(game.GetType("Lua.Wrapper.WAiActorController").Methods.Single(m => m.Name == "IsInFOV"
            && m.Parameters.Count == 2 && m.Parameters[1].ParameterType.Name == "Vector3"),
            "AfterSeesPlace", "1", "2");
        Last(Method(ai, "GetAcquireTargetOffsetMultiplier", 0), "AfterFirstShots", "this");
        Last(Method(ai, "CanBeRammedBy", 1), "AfterRammed", "this", "1");
        Last(Method("Seat", "GetRaycastExitPosition", 0), "AfterExit", "this");

        // Eyes at eye height instead of chest height: standing, crouched, lying down.
        MethodDefinition eyes = Method("ActorManager", "GetEyeOrigin", 3);
        Number(eyes, 1.4f, 1.58f);
        Number(eyes, 0.7f, 0.98f);
        Number(eyes, 0.2f, 0.48f);
        Number(Method(ai, "ShouldProneAtTargetRange", 1), 200f, 120f);

        CoverAnywhere();
        SafeDeath();
        SafeArrival();
    }

    // ---------- Moving our code into the game's DLL ----------

    static TypeDefinition from;

    static void CopyIn(ModuleDefinition ours)
    {
        var types = ours.Types.Where(t => t.Name != "<Module>" && t.Namespace == "SquadTacticsAI").ToList();
        if (types.Count != 1 || types[0].HasNestedTypes) throw new Exception("our code has to be one plain class");
        from = types[0];
        hooks = new TypeDefinition(from.Namespace, from.Name, from.Attributes, Map(from.BaseType));
        game.Types.Add(hooks);
        foreach (FieldDefinition field in from.Fields)
        {
            var copy = new FieldDefinition(field.Name, field.Attributes, Map(field.FieldType));
            if (field.HasConstant) copy.Constant = field.Constant;
            hooks.Fields.Add(copy);
        }
        // All of them first, because they call each other.
        foreach (MethodDefinition method in from.Methods)
        {
            var copy = new MethodDefinition(method.Name, method.Attributes, Map(method.ReturnType));
            copy.ImplAttributes = method.ImplAttributes;
            foreach (ParameterDefinition p in method.Parameters)
                copy.Parameters.Add(new ParameterDefinition(p.Name, p.Attributes, Map(p.ParameterType)));
            hooks.Methods.Add(copy);
        }
        for (int i = 0; i < from.Methods.Count; i++) CopyBody(from.Methods[i], hooks.Methods[i]);
    }

    static void CopyBody(MethodDefinition method, MethodDefinition copy)
    {
        if (method.Body.HasExceptionHandlers) throw new Exception(method.Name + ": can't move try and catch");
        method.Body.SimplifyMacros();
        copy.Body.InitLocals = method.Body.InitLocals;
        foreach (VariableDefinition v in method.Body.Variables)
            copy.Body.Variables.Add(new VariableDefinition(Map(v.VariableType)));
        var moved = new Dictionary<Instruction, Instruction>();
        foreach (Instruction i in method.Body.Instructions)
        {
            Instruction now = Instruction.Create(OpCodes.Nop);
            now.OpCode = i.OpCode;
            now.Operand = i.Operand;
            moved[i] = now;
            copy.Body.Instructions.Add(now);
        }
        foreach (Instruction i in copy.Body.Instructions)
        {
            object o = i.Operand;
            if (o is Instruction) i.Operand = moved[(Instruction)o];
            else if (o is Instruction[]) i.Operand = ((Instruction[])o).Select(x => moved[x]).ToArray();
            else if (o is VariableDefinition) i.Operand = copy.Body.Variables[((VariableDefinition)o).Index];
            else if (o is ParameterDefinition) i.Operand = copy.Parameters[((ParameterDefinition)o).Index];
            else if (o is TypeReference) i.Operand = Map((TypeReference)o);
            else if (o is FieldReference) i.Operand = Map((FieldReference)o);
            else if (o is MethodReference) i.Operand = Map((MethodReference)o);
        }
        copy.Body.OptimizeMacros();
    }

    // The same thing, seen from inside the game's DLL.
    static TypeReference Map(TypeReference type)
    {
        if (type is ByReferenceType) return new ByReferenceType(Map(((ByReferenceType)type).ElementType));
        if (type is ArrayType) return new ArrayType(Map(((ArrayType)type).ElementType), ((ArrayType)type).Rank);
        if (type is GenericParameter) return type;
        var generic = type as GenericInstanceType;
        if (generic != null)
        {
            var copy = new GenericInstanceType(Map(generic.ElementType));
            foreach (TypeReference argument in generic.GenericArguments) copy.GenericArguments.Add(Map(argument));
            return copy;
        }
        if (type is TypeSpecification) throw new Exception("can't move " + type.FullName);
        if (type.FullName == from.FullName) return hooks;
        if (type.Scope.Name != "Assembly-CSharp") return game.ImportReference(type);
        TypeDefinition own = game.GetType(type.FullName);
        if (own == null) throw new Exception("not in the game: " + type.FullName);
        return own;
    }

    static FieldReference Map(FieldReference field)
    {
        TypeReference owner = Map(field.DeclaringType);
        var own = owner as TypeDefinition;
        if (own != null) return own.Fields.Single(f => f.Name == field.Name);
        return game.ImportReference(field);
    }

    static MethodReference Map(MethodReference method)
    {
        var generic = method as GenericInstanceMethod;
        if (generic != null)
        {
            var copy = new GenericInstanceMethod(Map(generic.ElementMethod));
            foreach (TypeReference argument in generic.GenericArguments) copy.GenericArguments.Add(Map(argument));
            return copy;
        }
        TypeReference owner = Map(method.DeclaringType);
        var own = owner as TypeDefinition;
        if (own != null)
            return own.Methods.Single(m => m.Name == method.Name && m.Parameters.Count == method.Parameters.Count
                && m.Parameters.Select(p => p.ParameterType.FullName)
                    .SequenceEqual(method.Parameters.Select(p => p.ParameterType.FullName)));
        if (owner is GenericInstanceType && ((GenericInstanceType)owner).ElementType is TypeDefinition)
        {
            var open = (TypeDefinition)((GenericInstanceType)owner).ElementType;
            MethodDefinition found = open.Methods.Single(m => m.Name == method.Name
                && m.Parameters.Count == method.Parameters.Count);
            var copy = new MethodReference(found.Name, found.ReturnType, owner) { HasThis = found.HasThis };
            foreach (ParameterDefinition p in found.Parameters) copy.Parameters.Add(new ParameterDefinition(p.ParameterType));
            return copy;
        }
        return game.ImportReference(method);
    }

    // ---------- Finding things ----------

    static MethodDefinition Method(string type, string name, int count, string first = null)
    {
        TypeDefinition owner = game.GetType(type);
        var found = owner == null ? new List<MethodDefinition>() : owner.Methods.Where(m => m.Name == name
            && m.Parameters.Count == count
            && (first == null || m.Parameters[0].ParameterType.FullName == first)).ToList();
        if (found.Count != 1) throw new Exception(type + "." + name + ": found " + found.Count);
        return found[0];
    }

    static MethodReference Hook(string name)
    {
        return hooks.Methods.Single(m => m.Name == name);
    }

    // What to hand over: "this", the number of an argument (with & if ours may change it), or the
    // name of one of its fields (again with & if ours may change it).
    static IEnumerable<Instruction> Load(MethodDefinition method, string[] what)
    {
        foreach (string item in what)
        {
            int number;
            if (item[0] == '&' && char.IsDigit(item[1]))
            {
                yield return Instruction.Create(OpCodes.Ldarga, method.Parameters[int.Parse(item.Substring(1)) - 1]);
                continue;
            }
            if (int.TryParse(item, out number))
            {
                yield return Instruction.Create(OpCodes.Ldarg, method.Parameters[number - 1]);
                continue;
            }
            yield return Instruction.Create(OpCodes.Ldarg, method.Body.ThisParameter);
            if (item == "this") continue;
            string name = item.TrimStart('&');
            FieldDefinition field = method.DeclaringType.Fields.SingleOrDefault(f => f.Name == name);
            if (field == null) throw new Exception(method.Name + ": no field " + item);
            yield return Instruction.Create(item[0] == '&' ? OpCodes.Ldflda : OpCodes.Ldfld, field);
        }
    }

    // ---------- Changing things ----------

    // Before the game's own code. If ours returns false, the game's is skipped.
    static void First(MethodDefinition method, string name, params string[] what)
    {
        MethodReference hook = Hook(name);
        bool decides = hook.ReturnType.FullName == "System.Boolean";
        if (decides && method.ReturnType.FullName != "System.Void") throw new Exception(name + ": can't skip it");
        method.Body.SimplifyMacros();
        ILProcessor il = method.Body.GetILProcessor();
        Instruction start = method.Body.Instructions[0];
        var add = Load(method, what).ToList();
        add.Add(Instruction.Create(OpCodes.Call, hook));
        if (decides)
        {
            add.Add(Instruction.Create(OpCodes.Brtrue, start));
            add.Add(Instruction.Create(OpCodes.Ret));
        }
        foreach (Instruction instruction in add) il.InsertBefore(start, instruction);
        method.Body.OptimizeMacros();
    }

    // After the game's own code, wherever it returns. Ours may change the result.
    static void Last(MethodDefinition method, string name, params string[] what)
    {
        MethodReference hook = Hook(name);
        method.Body.SimplifyMacros();
        ILProcessor il = method.Body.GetILProcessor();
        var result = new VariableDefinition(method.ReturnType);
        method.Body.Variables.Add(result);
        method.Body.InitLocals = true;
        foreach (Instruction exit in method.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToList())
        {
            exit.OpCode = OpCodes.Stloc;            // the same instruction, so jumps to it still work
            exit.Operand = result;
            var add = Load(method, what).ToList();
            add.Add(Instruction.Create(OpCodes.Ldloca, result));
            add.Add(Instruction.Create(OpCodes.Call, hook));
            add.Add(Instruction.Create(OpCodes.Ldloc, result));
            add.Add(Instruction.Create(OpCodes.Ret));
            Instruction last = exit;
            foreach (Instruction instruction in add)
            {
                il.InsertAfter(last, instruction);
                last = instruction;
            }
        }
        method.Body.OptimizeMacros();
    }

    static void Number(MethodDefinition method, float from, float to)
    {
        var found = method.Body.Instructions.Where(i => i.OpCode == OpCodes.Ldc_R4 && (float)i.Operand == from).ToList();
        if (found.Count != 1) throw new Exception(method.Name + ": " + from + " is there " + found.Count + " times");
        found[0].Operand = to;
    }

    // Where the game asks "is he in a town?" before it looks for cover, ask us as well.
    static void CoverAnywhere()
    {
        TypeDefinition orders = game.GetType("AiActorController").NestedTypes.Single(t => t.Name.StartsWith("<AiOrders>"));
        MethodDefinition method = orders.Methods.Single(m => m.Name == "MoveNext");
        method.Body.SimplifyMacros();
        ILProcessor il = method.Body.GetILProcessor();
        var found = method.Body.Instructions.Where(i => i.OpCode == OpCodes.Ldfld
            && ((FieldReference)i.Operand).Name == "isInCqcZone").ToList();
        if (found.Count != 1) throw new Exception("looking for cover works differently now");
        il.InsertBefore(found[0], Instruction.Create(OpCodes.Dup));
        il.InsertAfter(found[0], Instruction.Create(OpCodes.Call, Hook("MayTakeCover")));
        method.Body.OptimizeMacros();
    }

    static void SafeArrival()
    {
        MethodDefinition method = Method("AiActorController", "PathDone", 0);
        var found = method.Body.Instructions.Where(i => i.OpCode == OpCodes.Callvirt
            && ((MethodReference)i.Operand).Name == "OnLeaderPathDone").ToList();
        if (found.Count != 1) throw new Exception("leaders arrive differently now");
        found[0].OpCode = OpCodes.Call;
        found[0].Operand = Hook("LeaderArrived");
    }

    static void SafeDeath()
    {
        MethodDefinition method = Method("Destructible", "Die", 1);
        var found = method.Body.Instructions.Where(i => i.OpCode == OpCodes.Callvirt
            && ((MethodReference)i.Operand).Name == "Invoke"
            && ((MethodReference)i.Operand).DeclaringType.FullName == "Lua.ScriptEvent`1<DamageInfo>").ToList();
        if (found.Count != 1) throw new Exception("destroying things works differently now");
        found[0].OpCode = OpCodes.Call;
        found[0].Operand = Hook("Died");
    }
}
