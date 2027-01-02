using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

// Makes a program of random but valid IL, to compare what it does with and without
// the detector: Rewrite <seed> <methods> <version of .NET to run it on> <file.dll>.
// The compilers use little of what IL allows, and the detector has to cope with all of it.
// What it generates has one thread, so its output is always the same and it has no races.
//
// Or damages a program that there is, as a bad disk or a tool that hides code would:
// Rewrite damage <seed> <from.dll> <to.dll>.

if (args[0] == "damage") return Damage.Do(new Random(int.Parse(args[1])), args[2], args[3]);
int seed = int.Parse(args[0]), methods = int.Parse(args[1]);
var assembly = new PersistedAssemblyBuilder(new AssemblyName("Random" + seed), typeof(object).Assembly);
new Generator(assembly.DefineDynamicModule("Random"), new Random(seed)).Make(methods, out MethodBuilder main);
MetadataBuilder metadata = assembly.GenerateMetadata(out BlobBuilder il, out BlobBuilder data);
var image = new BlobBuilder();
new ManagedPEBuilder(new PEHeaderBuilder(imageCharacteristics: Characteristics.ExecutableImage | Characteristics.LargeAddressAware), new MetadataRootBuilder(metadata), il, data,
    entryPoint: MetadataTokens.MethodDefinitionHandle(main.MetadataToken)).Serialize(image);
byte[] bytes = image.ToArray();
// It refers to the framework that made it. An older one has all that it uses too.
using (var pe = new PEReader(new MemoryStream(bytes)))
{
    MetadataReader reader = pe.GetMetadataReader();
    int row = pe.PEHeaders.MetadataStartOffset + reader.GetTableMetadataOffset(TableIndex.AssemblyRef);
    for (int i = 0; i < reader.GetTableRowCount(TableIndex.AssemblyRef); i++)
        bytes[row + i * reader.GetTableRowSize(TableIndex.AssemblyRef)] = byte.Parse(args[2]);
}
File.WriteAllBytes(args[3], bytes);
return 0;

enum T { I4, I8, R4, R8, Obj, Struct }

class Generator(ModuleBuilder module, Random random)
{
    static readonly OpCode[] Arithmetic = [OpCodes.Add, OpCodes.Sub, OpCodes.Mul, OpCodes.Xor, OpCodes.And, OpCodes.Or];
    static readonly T[] Types = Enum.GetValues<T>();

    record Method(MethodBuilder Builder, T Result, T[] Parameters);

    readonly List<Method> made = [];
    readonly List<MethodBuilder> generic = [];
    readonly Dictionary<T, FieldBuilder[]> statics = [], fields = [], parts = [];
    TypeBuilder node = null!, value = null!, box = null!;
    FieldBuilder fuel = null!, shared = null!, next = null!, boxed = null!, boxedShared = null!, bytes = null!, from = null!;
    readonly Dictionary<T, FieldBuilder> arrays = [];
    ConstructorBuilder newNode = null!, newBox = null!;

    ILGenerator il = null!;
    readonly Dictionary<T, List<LocalBuilder>> locals = [];
    T[] parameters = [];
    LocalBuilder result = null!, block = null!;
    Label end;
    int protectedBy, handlers, loops;

    int Next(int n) => random.Next(n);
    bool Chance(int percent) => random.Next(100) < percent;
    X Any<X>(IReadOnlyList<X> of) => of[random.Next(of.Count)];
    Type Clr(T t) => t switch { T.I4 => typeof(int), T.I8 => typeof(long), T.R4 => typeof(float), T.R8 => typeof(double), T.Obj => typeof(object), _ => value };

    public void Make(int count, out MethodBuilder main)
    {
        value = module.DefineType("Value", TypeAttributes.Public | TypeAttributes.SequentialLayout, typeof(ValueType));
        foreach (T t in Types.Where(t => t != T.Struct)) parts[t] = [value.DefineField("part" + t, Clr(t), FieldAttributes.Public)];
        value.DefineField("small", typeof(byte), FieldAttributes.Public);

        node = module.DefineType("Node", TypeAttributes.Public);
        foreach (T t in Types)
        {
            fields[t] = [node.DefineField("a" + t, Clr(t), FieldAttributes.Public), node.DefineField("b" + t, Clr(t), FieldAttributes.Public)];
            statics[t] = [node.DefineField("s" + t, Clr(t), FieldAttributes.Public | FieldAttributes.Static), node.DefineField("t" + t, Clr(t), FieldAttributes.Public | FieldAttributes.Static)];
            arrays[t] = node.DefineField("array" + t, Clr(t).MakeArrayType(), FieldAttributes.Public | FieldAttributes.Static);
        }
        foreach (T t in new[] { T.I4, T.Obj }) statics[t][1].SetCustomAttribute(new CustomAttributeBuilder(typeof(ThreadStaticAttribute).GetConstructor([])!, []));
        next = node.DefineField("next", node, FieldAttributes.Public);
        fuel = node.DefineField("fuel", typeof(int), FieldAttributes.Public | FieldAttributes.Static);
        shared = node.DefineField("shared", node, FieldAttributes.Public | FieldAttributes.Static);
        bytes = node.DefineField("bytes", typeof(byte[]), FieldAttributes.Public | FieldAttributes.Static);
        from = node.DefineField("from", typeof(byte[]), FieldAttributes.Public | FieldAttributes.Static);
        newNode = node.DefineDefaultConstructor(MethodAttributes.Public);

        box = module.DefineType("Box", TypeAttributes.Public);
        boxed = box.DefineField("value", box.DefineGenericParameters("X")[0], FieldAttributes.Public);
        boxedShared = box.DefineField("shared", boxed.FieldType, FieldAttributes.Public | FieldAttributes.Static);
        newBox = box.DefineDefaultConstructor(MethodAttributes.Public);

        TypeBuilder program = module.DefineType("Program", TypeAttributes.Public);
        for (int i = 0; i < 1 + count / 10; i++) Generic(program, i);
        for (int i = 0; i < count; i++) Ordinary(program, i);
        main = Main(program);
        foreach (TypeBuilder t in new[] { value, node, box, program }) t.CreateType();
    }

    // ------------------------------------------------------------- methods --

    void Ordinary(TypeBuilder program, int number)
    {
        parameters = [.. Enumerable.Range(0, Next(5)).Select(_ => Any(Types))];
        T returns = Any(Types);
        MethodBuilder method = program.DefineMethod("M" + number, MethodAttributes.Public | MethodAttributes.Static, Clr(returns), [.. parameters.Select(Clr)]);
        if (Chance(15)) method.SetImplementationFlags(MethodImplAttributes.Synchronized);
        if (Chance(15)) method.SetImplementationFlags(method.GetMethodImplementationFlags() | MethodImplAttributes.AggressiveOptimization);
        il = method.GetILGenerator();
        locals.Clear();
        protectedBy = loops = 0;
        foreach (T t in Types) locals[t] = [.. Enumerable.Range(0, 1 + Next(3)).Select(_ => il.DeclareLocal(Clr(t)))];
        result = il.DeclareLocal(Clr(returns));
        block = il.DeclareLocal(typeof(byte).MakePointerType());
        end = il.DefineLabel();

        // Sometimes the very first instruction is where a loop goes back to.
        Label first = il.DefineLabel();
        il.MarkLabel(first);
        il.Emit(OpCodes.Ldsfld, fuel);
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Sub);
        il.Emit(OpCodes.Dup);
        il.Emit(OpCodes.Stsfld, fuel);
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Blt, end);
        if (Chance(20))
        {
            il.Emit(OpCodes.Ldc_I4, 8 + Next(100));
            il.Emit(OpCodes.Localloc);
            il.Emit(OpCodes.Stloc, block);
        }
        for (int i = Chance(3) ? 300 : 2 + Next(6); i > 0; i--) Statement(3);
        if (Chance(30))
        {
            Expression(T.I4, 1);
            il.Emit(OpCodes.Ldc_I4_7);
            il.Emit(OpCodes.And);
            il.Emit(Chance(50) ? OpCodes.Brfalse : OpCodes.Brtrue, first);
        }
        List<Method> same = [.. made.Where(m => m.Result == returns)];
        if (same.Count > 0 && Chance(40))
        {
            Method to = Any(same);
            foreach (T t in to.Parameters) Expression(t, 1);
            il.Emit(OpCodes.Tailcall);
            il.Emit(OpCodes.Call, to.Builder);
        }
        else Expression(returns, 3);
        il.Emit(OpCodes.Ret);
        il.MarkLabel(end);
        il.Emit(OpCodes.Ldloc, result);
        il.Emit(OpCodes.Ret);
        made.Add(new(method, returns, parameters));
    }

    // Moves values of a type that isn't known between all the places that can hold one.
    void Generic(TypeBuilder program, int number)
    {
        MethodBuilder method = program.DefineMethod("G" + number, MethodAttributes.Public | MethodAttributes.Static);
        Type x = method.DefineGenericParameters("X")[0];
        method.SetReturnType(typeof(string));
        method.SetParameters(x, x.MakeArrayType(), x.MakeByRefType());
        il = method.GetILGenerator();
        LocalBuilder local = il.DeclareLocal(x), holder = il.DeclareLocal(box.MakeGenericType(x));
        FieldInfo field = TypeBuilder.GetField(holder.LocalType, boxed), common = TypeBuilder.GetField(holder.LocalType, boxedShared);
        il.Emit(OpCodes.Newobj, TypeBuilder.GetConstructor(holder.LocalType, newBox));
        il.Emit(OpCodes.Stloc, holder);
        void Load(int from)
        {
            switch (from)
            {
            case 0: il.Emit(OpCodes.Ldarg_0); break;
            case 1: il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Ldc_I4, Next(3)); il.Emit(OpCodes.Ldelem, x); break;
            case 2: il.Emit(OpCodes.Ldarg_2); if (Chance(30)) il.Emit(OpCodes.Volatile); il.Emit(OpCodes.Ldobj, x); break;
            case 3: il.Emit(OpCodes.Ldloc, local); break;
            case 4: il.Emit(OpCodes.Ldloc, holder); il.Emit(OpCodes.Ldfld, field); break;
            case 5: il.Emit(OpCodes.Ldsfld, common); break;
            case 6: il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Ldc_I4, Next(3)); il.Emit(OpCodes.Readonly); il.Emit(OpCodes.Ldelema, x); il.Emit(OpCodes.Ldobj, x); break;
            default: Load(Next(7)); il.Emit(OpCodes.Box, x); il.Emit(OpCodes.Unbox_Any, x); break;
            }
        }
        for (int i = 3 + Next(12); i > 0; i--)
            switch (Next(8))
            {
            case 0: Load(Next(8)); il.Emit(OpCodes.Starg_S, (byte)0); break;
            case 1: il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Ldc_I4, Next(3)); Load(Next(8)); il.Emit(OpCodes.Stelem, x); break;
            case 2: il.Emit(OpCodes.Ldarg_2); Load(Next(8)); if (Chance(30)) il.Emit(OpCodes.Volatile); il.Emit(OpCodes.Stobj, x); break;
            case 3: Load(Next(8)); il.Emit(OpCodes.Stloc, local); break;
            case 4: il.Emit(OpCodes.Ldloc, holder); Load(Next(8)); il.Emit(OpCodes.Stfld, field); break;
            case 5: Load(Next(8)); il.Emit(OpCodes.Stsfld, common); break;
            case 6: il.Emit(OpCodes.Ldloc, holder); il.Emit(OpCodes.Ldflda, field); il.Emit(OpCodes.Ldarg_2); il.Emit(OpCodes.Cpobj, x); break;
            case 7: il.Emit(OpCodes.Ldloc, holder); il.Emit(OpCodes.Ldflda, field); il.Emit(OpCodes.Initobj, x); break;
            }
        Load(Next(8));
        il.Emit(OpCodes.Box, x);
        il.Emit(OpCodes.Pop);
        Load(1);
        il.Emit(OpCodes.Stloc, local);
        il.Emit(OpCodes.Ldloca, local);
        il.Emit(OpCodes.Constrained, x);
        il.Emit(OpCodes.Callvirt, typeof(object).GetMethod("ToString")!);
        il.Emit(OpCodes.Ret);
        generic.Add(method);
    }

    // ---------------------------------------------------------- statements --

    void Body(int depth)
    {
        for (int i = 1 + Next(3); i > 0; i--) Statement(depth);
    }

    void Statement(int depth)
    {
        T type = Any(Types);
        switch (Next(depth > 0 ? 26 : 14))
        {
        case 0: Expression(type, 3); il.Emit(OpCodes.Stloc, Any(locals[type])); break;
        case 1:
            Expression(type, 3);
            Volatile(type);
            il.Emit(OpCodes.Stsfld, Any(statics[type]));
            break;
        case 2:
            Node(type != T.Struct);
            Expression(type, 2);
            if (type != T.Struct && Chance(15)) il.Emit(OpCodes.Unaligned, (byte)1);
            Volatile(type);
            il.Emit(OpCodes.Stfld, Any(fields[type]));
            break;
        case 3: Element(type, type != T.Struct); Expression(type, 2); StoreElement(type); break;
        case 4: Address(type); Expression(type, 2); StoreIndirect(type); break;
        case 5: Address(type); il.Emit(OpCodes.Initobj, Clr(type)); break;
        case 6: Address(type); Address(type); il.Emit(OpCodes.Cpobj, Clr(type)); break;
        case 7: Address(T.Struct); type = Any(Types.Where(t => t != T.Struct).ToArray()); Expression(type, 2); il.Emit(OpCodes.Stfld, parts[type][0]); break;
        case 8: Expression(type, 3); il.Emit(OpCodes.Pop); break;
        case 9:
            Block(Next(40));
            break;
        case 10:
            Address(T.I4);
            Expression(T.I4, 1);
            if (Chance(50)) il.Emit(OpCodes.Call, typeof(Volatile).GetMethod("Write", [typeof(int).MakeByRefType(), typeof(int)])!);
            else
            {
                il.Emit(OpCodes.Call, typeof(Interlocked).GetMethod(Any(["Add", "Exchange", "Or"]), [typeof(int).MakeByRefType(), typeof(int)])!);
                il.Emit(OpCodes.Pop);
            }
            break;
        case 11: Node(); Node(); il.Emit(OpCodes.Stfld, next); break;
        case 12: if (parameters.Length > 0) { int n = Next(parameters.Length); Expression(parameters[n], 2); il.Emit(OpCodes.Starg, (short)n); } break;
        case 13: // smaller than what's on the stack
            Address(T.I8);
            Expression(T.I4, 1);
            il.Emit(Any([OpCodes.Stind_I1, OpCodes.Stind_I2]));
            break;
        case 14: case 15:
            Label otherwise = il.DefineLabel(), after = il.DefineLabel();
            Condition(otherwise);
            Body(depth - 1);
            if (Chance(50))
            {
                il.Emit(OpCodes.Br, after);
                il.MarkLabel(otherwise);
                Body(depth - 1);
            }
            else il.MarkLabel(otherwise);
            il.MarkLabel(after);
            break;
        case 16: case 17: Loop(depth); break;
        case 18:
            Label[] cases = [.. Enumerable.Range(0, 2 + Next(4)).Select(_ => il.DefineLabel())];
            Label done = il.DefineLabel();
            Expression(T.I4, 2);
            il.Emit(OpCodes.Switch, cases);
            Body(depth - 1);
            foreach (Label c in cases)
            {
                if (Chance(70)) il.Emit(OpCodes.Br, done);
                il.MarkLabel(c);
                Body(depth - 1);
            }
            il.MarkLabel(done);
            break;
        case 19: case 20: case 21: Protected(depth); break;
        case 22: Lock(depth); break;
        case 23: // out of the middle, from however deep
            Label stay = il.DefineLabel();
            Condition(stay);
            il.Emit(protectedBy > 0 ? OpCodes.Leave : OpCodes.Br, end);
            il.MarkLabel(stay);
            break;
        case 24:
            Label fine = il.DefineLabel();
            Condition(fine);
            il.Emit(OpCodes.Newobj, Any([typeof(InvalidOperationException), typeof(ArgumentException), typeof(FormatException)]).GetConstructor([])!);
            il.Emit(OpCodes.Throw);
            il.MarkLabel(fine);
            break;
        case 25: Generic(); il.Emit(OpCodes.Pop); break;
        }
    }

    void Block(int size)
    {
        bool copy = Chance(50);
        Bytes(bytes, size);
        if (copy) Bytes(from, size);
        else Expression(T.I4, 1);
        il.Emit(OpCodes.Ldc_I4, size);
        if (Chance(50)) il.Emit(OpCodes.Unaligned, (byte)1);
        if (Chance(20)) il.Emit(OpCodes.Volatile);
        il.Emit(copy ? OpCodes.Cpblk : OpCodes.Initblk);
    }

    void Bytes(FieldInfo array, int size)
    {
        il.Emit(OpCodes.Ldsfld, array);
        il.Emit(OpCodes.Ldc_I4, Next(64 - size));
        il.Emit(OpCodes.Ldelema, typeof(byte));
    }

    void Condition(Label otherwise)
    {
        if (Chance(50))
        {
            Expression(T.I4, 2);
            il.Emit(Any([OpCodes.Brtrue, OpCodes.Brfalse]), otherwise);
            return;
        }
        T type = Any([T.I4, T.I8, T.R4, T.R8]);
        Expression(type, 1);
        Expression(type, 1);
        il.Emit(Any([OpCodes.Beq, OpCodes.Bne_Un, OpCodes.Blt, OpCodes.Bge, OpCodes.Bgt_Un, OpCodes.Ble_Un]), otherwise);
    }

    void Loop(int depth)
    {
        if (loops == 2) return;
        loops++;
        LocalBuilder i = il.DeclareLocal(typeof(int));
        Label top = il.DefineLabel(), test = il.DefineLabel();
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Stloc, i);
        bool first = Chance(50);
        if (first) il.Emit(OpCodes.Br, test);
        il.MarkLabel(top);
        Body(depth - 1);
        il.Emit(OpCodes.Ldloc, i);
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Add);
        il.Emit(OpCodes.Stloc, i);
        il.MarkLabel(test);
        il.Emit(OpCodes.Ldloc, i);
        il.Emit(OpCodes.Ldc_I4, 1 + Next(6));
        il.Emit(OpCodes.Blt, top);
        loops--;
    }

    void Protected(int depth)
    {
        il.BeginExceptionBlock();
        protectedBy++;
        Body(depth - 1);
        // The writer lists a try in a handler after the one around it. That isn't valid, and filters don't work then.
        int kind = Next(5);
        if (kind == 2 && handlers > 0) kind = 0;
        handlers++;
        if (kind is 0 or 1 or 4)
        {
            il.BeginCatchBlock(Any([typeof(InvalidOperationException), typeof(ArgumentException), typeof(Exception)]));
            Caught();
            Body(depth - 1);
            if (Chance(20)) il.Emit(OpCodes.Rethrow);
        }
        if (kind == 1)
        {
            il.BeginCatchBlock(typeof(SystemException));
            Caught();
            Body(depth - 1);
        }
        if (kind == 2)
        {
            il.BeginExceptFilterBlock();
            il.Emit(OpCodes.Pop);
            Expression(T.I4, 2);
            il.Emit(OpCodes.Ldc_I4_1);
            il.Emit(OpCodes.And);
            il.BeginCatchBlock(null);
            Caught();
            for (int i = 1 + Next(3); i > 0; i--) Statement(0);
        }
        if (kind is 3 or 4)
        {
            if (kind == 3 && Chance(40)) il.BeginFaultBlock();
            else il.BeginFinallyBlock();
            // Nothing can leave this one.
            for (int i = 1 + Next(3); i > 0; i--) Statement(0);
        }
        handlers--;
        protectedBy--;
        il.EndExceptionBlock();
    }

    void Caught()
    {
        il.Emit(OpCodes.Callvirt, typeof(object).GetMethod("GetType")!);
        il.Emit(OpCodes.Callvirt, typeof(Type).GetProperty("FullName")!.GetMethod!);
        il.Emit(OpCodes.Stsfld, statics[T.Obj][0]);
    }

    void Lock(int depth)
    {
        LocalBuilder on = il.DeclareLocal(typeof(object)), taken = il.DeclareLocal(typeof(bool));
        il.Emit(OpCodes.Ldsfld, shared);
        il.Emit(OpCodes.Stloc, on);
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Stloc, taken);
        il.BeginExceptionBlock();
        protectedBy++;
        il.Emit(OpCodes.Ldloc, on);
        il.Emit(OpCodes.Ldloca, taken);
        il.Emit(OpCodes.Call, typeof(Monitor).GetMethod("Enter", [typeof(object), typeof(bool).MakeByRefType()])!);
        Body(depth - 1);
        il.BeginFinallyBlock();
        Label not = il.DefineLabel();
        il.Emit(OpCodes.Ldloc, taken);
        il.Emit(OpCodes.Brfalse_S, not);
        il.Emit(OpCodes.Ldloc, on);
        il.Emit(OpCodes.Call, typeof(Monitor).GetMethod("Exit", [typeof(object)])!);
        il.MarkLabel(not);
        protectedBy--;
        il.EndExceptionBlock();
    }

    void Volatile(T type)
    {
        if (type != T.Struct && Chance(20)) il.Emit(OpCodes.Volatile);
    }

    // --------------------------------------------------------- expressions --

    // A node, or now and then null. Not for a struct to go in: .NET 9 looks at where
    // it goes before the call that makes it, though the code says to do that after.
    void Node(bool orNull = true)
    {
        int kind = orNull ? Next(20) : 5;
        if (kind == 0) il.Emit(OpCodes.Ldnull);
        else if (kind < 5) il.Emit(OpCodes.Newobj, newNode);
        else il.Emit(OpCodes.Ldsfld, shared);
        if (orNull && Chance(10)) il.Emit(OpCodes.Ldfld, next);
    }

    // An array and an index, which now and then is outside.
    void Element(T type, bool orOutside = true)
    {
        if (orOutside && Chance(3)) il.Emit(OpCodes.Ldnull);
        else il.Emit(OpCodes.Ldsfld, arrays[type]);
        if (orOutside && Chance(5)) il.Emit(OpCodes.Ldc_I4, Any([-1, 8, int.MaxValue]));
        else if (Chance(50)) il.Emit(OpCodes.Ldc_I4, Next(8));
        else
        {
            Expression(T.I4, 1);
            il.Emit(OpCodes.Ldc_I4_7);
            il.Emit(OpCodes.And);
            if (Chance(30)) il.Emit(OpCodes.Conv_I);
        }
    }

    void Address(T type)
    {
        switch (Next(6))
        {
        case 0: il.Emit(OpCodes.Ldloca, Any(locals[type])); break;
        case 1: // not of null: optimized code can find out later that it is
            if (Chance(20)) il.Emit(OpCodes.Newobj, newNode);
            else il.Emit(OpCodes.Ldsfld, shared);
            il.Emit(OpCodes.Ldflda, Any(fields[type]));
            break;
        case 2: Element(type); il.Emit(OpCodes.Ldelema, Clr(type)); break;
        case 3 when type != T.Struct: Address(T.Struct); il.Emit(OpCodes.Ldflda, parts[type][0]); break;
        default: il.Emit(OpCodes.Ldsflda, Any(statics[type])); break;
        }
    }

    void LoadElement(T type) =>
        Pick(type, OpCodes.Ldelem, [OpCodes.Ldelem_I4, OpCodes.Ldelem_U4], OpCodes.Ldelem_I8, OpCodes.Ldelem_R4, OpCodes.Ldelem_R8, OpCodes.Ldelem_Ref);

    void StoreElement(T type) =>
        Pick(type, OpCodes.Stelem, [OpCodes.Stelem_I4], OpCodes.Stelem_I8, OpCodes.Stelem_R4, OpCodes.Stelem_R8, OpCodes.Stelem_Ref);

    void LoadIndirect(T type)
    {
        if (type != T.Struct && Chance(20)) il.Emit(OpCodes.Volatile);
        Pick(type, OpCodes.Ldobj, [OpCodes.Ldind_I4, OpCodes.Ldind_U4], OpCodes.Ldind_I8, OpCodes.Ldind_R4, OpCodes.Ldind_R8, OpCodes.Ldind_Ref);
    }

    void StoreIndirect(T type)
    {
        if (type != T.Struct && Chance(20)) il.Emit(OpCodes.Volatile);
        Pick(type, OpCodes.Stobj, [OpCodes.Stind_I4], OpCodes.Stind_I8, OpCodes.Stind_R4, OpCodes.Stind_R8, OpCodes.Stind_Ref);
    }

    void Pick(T type, OpCode any, OpCode[] i4, OpCode i8, OpCode r4, OpCode r8, OpCode reference)
    {
        if (type == T.Struct || Chance(30)) il.Emit(any, Clr(type));
        else il.Emit(type switch { T.I4 => Any(i4), T.I8 => i8, T.R4 => r4, T.R8 => r8, _ => reference });
    }

    void Generic()
    {
        T type = Any([T.I4, T.I8, T.R8, T.Obj, T.Struct]);
        Type clr = Clr(type);
        LocalBuilder at = locals[type][0];
        Expression(type, 1);
        il.Emit(OpCodes.Ldsfld, arrays[type]);
        il.Emit(OpCodes.Ldloca, at);
        il.Emit(OpCodes.Call, Any(generic).MakeGenericMethod(clr));
    }

    void Expression(T type, int depth)
    {
        if (depth <= 0 || Chance(20))
        {
            if (Chance(60) || type == T.Struct) il.Emit(OpCodes.Ldloc, Any(locals[type]));
            else
                switch (type)
                {
                case T.I4: il.Emit(OpCodes.Ldc_I4, Chance(50) ? Next(10) : random.Next()); break;
                case T.I8: il.Emit(OpCodes.Ldc_I8, random.NextInt64()); break;
                case T.R4: il.Emit(OpCodes.Ldc_R4, Next(100) / 4f); break;
                case T.R8: il.Emit(OpCodes.Ldc_R8, Next(100) / 8.0); break;
                default: il.Emit(OpCodes.Ldstr, "text" + Next(10)); break;
                }
            return;
        }
        switch (Next(12))
        {
        case 0: Volatile(type); il.Emit(OpCodes.Ldsfld, Any(statics[type])); return;
        case 1: Node(); Volatile(type); il.Emit(OpCodes.Ldfld, Any(fields[type])); return;
        case 2: Element(type); LoadElement(type); return;
        case 3: Address(type); LoadIndirect(type); return;
        case 4 when type != T.Struct: // out of a struct that has no address
            Expression(T.Struct, depth - 1);
            il.Emit(OpCodes.Ldfld, parts[type][0]);
            return;
        case 5 when made.Count > 0:
            List<Method> fitting = [.. made.Where(m => m.Result == type)];
            if (fitting.Count == 0) break;
            Method to = Any(fitting);
            foreach (T t in to.Parameters) Expression(t, depth - 1);
            if (Chance(80) || to.Parameters.Contains(T.Struct) || type == T.Struct) il.Emit(OpCodes.Call, to.Builder); // it can't write the signature otherwise
            else
            {
                il.Emit(OpCodes.Ldftn, to.Builder);
                il.EmitCalli(OpCodes.Calli, CallingConventions.Standard, Clr(type), [.. to.Parameters.Select(Clr)], null);
            }
            return;
        case 6: // branches with things on the stack
            Label other = il.DefineLabel(), after = il.DefineLabel();
            Expression(T.I4, depth - 1);
            il.Emit(OpCodes.Brtrue, other);
            Expression(type, depth - 1);
            il.Emit(OpCodes.Br, after);
            il.MarkLabel(other);
            Expression(type, depth - 1);
            il.MarkLabel(after);
            return;
        case 7 when parameters.Contains(type):
            il.Emit(OpCodes.Ldarg, (short)Any(Enumerable.Range(0, parameters.Length).Where(n => parameters[n] == type).ToArray()));
            return;
        case 8 when type != T.Struct: Expression(type, depth - 1); il.Emit(OpCodes.Dup); il.Emit(OpCodes.Pop); return;
        }
        switch (type)
        {
        case T.I4:
            switch (Next(6))
            {
            case 0: Expression(T.I8, depth - 1); il.Emit(Any([OpCodes.Conv_I4, OpCodes.Conv_U1, OpCodes.Conv_I2])); return;
            case 1: Compared(Any([T.I4, T.I8, T.R4, T.R8]), depth); return;
            case 2: Address(T.I8); il.Emit(Any([OpCodes.Ldind_I1, OpCodes.Ldind_U1, OpCodes.Ldind_I2, OpCodes.Ldind_U2])); return;
            case 3: Address(T.I4); il.Emit(OpCodes.Call, typeof(Volatile).GetMethod("Read", [typeof(int).MakeByRefType()])!); return;
            case 4:
                Address(T.I4);
                Expression(T.I4, 1);
                Expression(T.I4, 1);
                il.Emit(OpCodes.Call, typeof(Interlocked).GetMethod("CompareExchange", [typeof(int).MakeByRefType(), typeof(int), typeof(int)])!);
                return;
            }
            break;
        case T.I8:
            if (Chance(40)) { Expression(T.I4, depth - 1); il.Emit(Any([OpCodes.Conv_I8, OpCodes.Conv_U8])); return; }
            if (Chance(20)) { Bytes(bytes, 8); il.Emit(OpCodes.Unaligned, (byte)1); il.Emit(OpCodes.Ldind_I8); return; }
            break;
        case T.R4: if (Chance(40)) { Expression(T.I4, depth - 1); il.Emit(OpCodes.Conv_R4); return; } break;
        case T.R8: if (Chance(40)) { Expression(T.R4, depth - 1); il.Emit(OpCodes.Conv_R8); return; } break;
        case T.Obj:
            if (Chance(50)) { Generic(); return; }
            T of = Any([T.I4, T.I8, T.Struct]);
            Expression(of, depth - 1);
            il.Emit(OpCodes.Box, Clr(of));
            if (of == T.I4 && Chance(50)) { il.Emit(OpCodes.Unbox, typeof(int)); il.Emit(OpCodes.Ldind_I4); il.Emit(OpCodes.Box, typeof(int)); }
            return;
        case T.Struct: Address(T.Struct); il.Emit(OpCodes.Ldobj, value); return;
        }
        Expression(type, depth - 1);
        Expression(type, depth - 1);
        il.Emit(Arithmetic[Next(type is T.R4 or T.R8 ? 3 : Arithmetic.Length)]);
    }

    void Compared(T type, int depth)
    {
        Expression(type, depth - 1);
        Expression(type, depth - 1);
        il.Emit(Any([OpCodes.Ceq, OpCodes.Clt, OpCodes.Cgt, OpCodes.Clt_Un]));
    }

    // ---------------------------------------------------------------- main --

    // Calls each method three times, and prints what it returns or throws and what it
    // leaves in the static fields. It's IL as well, so there is only one file.
    MethodBuilder Main(TypeBuilder program)
    {
        MethodBuilder show = program.DefineMethod("Show", MethodAttributes.Static, typeof(void), [typeof(string), typeof(object)]);
        il = show.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Call, typeof(string).GetMethod("Concat", [typeof(object), typeof(object)])!);
        il.Emit(OpCodes.Call, Print);
        il.Emit(OpCodes.Ret);

        MethodBuilder reset = program.DefineMethod("Reset", MethodAttributes.Static, typeof(void), []);
        il = reset.GetILGenerator();
        il.Emit(OpCodes.Ldc_I4, 2000);
        il.Emit(OpCodes.Stsfld, fuel);
        il.Emit(OpCodes.Newobj, newNode);
        il.Emit(OpCodes.Stsfld, shared);
        foreach (T t in Types)
        {
            il.Emit(OpCodes.Ldc_I4_8);
            il.Emit(OpCodes.Newarr, Clr(t));
            il.Emit(OpCodes.Stsfld, arrays[t]);
            foreach (FieldBuilder f in statics[t]) { il.Emit(OpCodes.Ldsflda, f); il.Emit(OpCodes.Initobj, Clr(t)); }
        }
        foreach (FieldBuilder f in new[] { bytes, from })
        {
            il.Emit(OpCodes.Ldc_I4, 64);
            il.Emit(OpCodes.Newarr, typeof(byte));
            il.Emit(OpCodes.Stsfld, f);
        }
        for (int i = 0; i < 64; i++)
        {
            il.Emit(OpCodes.Ldsfld, from);
            il.Emit(OpCodes.Ldc_I4, i);
            il.Emit(OpCodes.Ldc_I4, i * 7);
            il.Emit(OpCodes.Stelem_I1);
        }
        il.Emit(OpCodes.Ret);

        // What Box<X>.shared holds is left over from the methods before, which is fine.
        MethodBuilder[] parts = [.. made.Chunk(50).Select((some, n) => Calls(program, n, some, show, reset))];
        MethodBuilder main = program.DefineMethod("Main", MethodAttributes.Public | MethodAttributes.Static, typeof(int), []);
        il = main.GetILGenerator();
        foreach (MethodBuilder part in parts) il.Emit(OpCodes.Call, part);
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Ret);
        return main;
    }

    static readonly MethodInfo Print = typeof(Console).GetMethod("WriteLine", [typeof(string)])!;

    MethodBuilder Calls(TypeBuilder program, int number, Method[] methods, MethodBuilder show, MethodBuilder reset)
    {
        MethodBuilder calls = program.DefineMethod("Calls" + number, MethodAttributes.Static, typeof(void), []);
        il = calls.GetILGenerator();
        Dictionary<T, LocalBuilder> of = Types.ToDictionary(t => t, t => il.DeclareLocal(Clr(t)));
        foreach (T t in Types) locals[t] = [of[t]];
        foreach (Method m in methods)
            for (int time = 0; time < 3; time++)
            {
                string name = $"{m.Builder.Name} {time}: ";
                il.Emit(OpCodes.Call, reset);
                il.BeginExceptionBlock();
                foreach (T t in m.Parameters) Expression(t, 0);
                il.Emit(OpCodes.Call, m.Builder);
                Show(name, m.Result);
                il.BeginCatchBlock(typeof(Exception));
                il.Emit(OpCodes.Callvirt, typeof(object).GetMethod("GetType")!);
                il.Emit(OpCodes.Stloc, of[T.Obj]);
                il.Emit(OpCodes.Ldstr, name + "throws ");
                il.Emit(OpCodes.Ldloc, of[T.Obj]);
                il.Emit(OpCodes.Call, show);
                il.EndExceptionBlock();
                foreach (T t in Types.Where(t => t != T.Struct))
                {
                    il.Emit(OpCodes.Ldsfld, statics[t][0]);
                    Show("  ", t);
                }
                il.Emit(OpCodes.Ldsfld, bytes);
                il.Emit(OpCodes.Call, typeof(Convert).GetMethod("ToHexString", [typeof(byte[])])!);
                Show("  ", T.Obj);
            }
        il.Emit(OpCodes.Ret);
        return calls;

        void Show(string name, T type)
        {
            if (type == T.Struct) { il.Emit(OpCodes.Ldfld, parts[T.I8][0]); type = T.I8; }
            il.Emit(OpCodes.Box, type == T.Obj ? typeof(object) : Clr(type));
            il.Emit(OpCodes.Stloc, of[T.Obj]);
            il.Emit(OpCodes.Ldstr, name);
            il.Emit(OpCodes.Ldloc, of[T.Obj]);
            il.Emit(OpCodes.Call, show);
        }
    }
}

static class Damage
{
    // What signatures are made of, which does the most harm.
    static readonly byte[] Likely = [0x0F, 0x13, 0x14, 0x15, 0x1B, 0x1D, 0x1E, 0x1F, 0x45, 0x80, 0xC0, 0xFF];

    public static int Do(Random random, string from, string to)
    {
        byte[] bytes = File.ReadAllBytes(from);
        using var pe = new PEReader(new MemoryStream(bytes));
        MetadataReader reader = pe.GetMetadataReader();
        int start = pe.PEHeaders.MetadataStartOffset + reader.GetHeapMetadataOffset(HeapIndex.Blob), size = reader.GetHeapSize(HeapIndex.Blob);
        for (int n = 1 << random.Next(4); n > 0; n--)
            bytes[start + random.Next(1, size)] = random.Next(13) is var i && i < Likely.Length ? Likely[i] : (byte)random.Next(256);
        File.WriteAllBytes(to, bytes);
        return 0;
    }
}
