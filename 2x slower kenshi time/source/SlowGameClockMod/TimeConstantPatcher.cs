using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace SlowGameClock;

/// <summary>
/// Rewrites inlined time-conversion constants in Meitou's own assemblies.
/// Third-party mod assemblies are deliberately not scanned or patched.
/// </summary>
internal static class TimeConstantPatcher
{
    // 2.0 means twice as many real seconds for one in-game hour.
    private const double TimeMultiplier = 2.0;

    // Meitou's assemblies as built by this checkout. Do not add third-party mod DLLs here.
    private static readonly HashSet<string> EngineAssemblyNames = new(StringComparer.Ordinal)
    {
        "Meitou.Simulation",
        "MeitouClient"
    };

    private static readonly Dictionary<long, long> DoubleBits = new();
    private static readonly Dictionary<int, int> SingleBits = new();
    private static readonly Dictionary<long, long> Int64Values = new();
    private static readonly Dictionary<int, int> Int32Values = new();

    private static readonly Dictionary<ushort, OpCode> OpCodeMap = BuildOpCodeMap();
    private static Action<string>? _log;

    private static int _secondsFields;
    private static int _hoursPerTickFields;
    private static int _gameHoursPerSecondFields;
    private static int _corpseTicksFields;

    internal static void Install(Harmony harmony, Action<string> log)
    {
        _log = log;
        ClearTables();

        Assembly[] engineAssemblies = AppDomain.CurrentDomain
            .GetAssemblies()
            .Where(a => EngineAssemblyNames.Contains(a.GetName().Name ?? string.Empty))
            .ToArray();

        if (engineAssemblies.Length == 0)
            throw new InvalidOperationException("SlowGameClock could not find Meitou.Simulation or MeitouClient in the loaded assemblies.");

        DiscoverTimeConstants(engineAssemblies);

        // These two are the essential clock/calendar conversions reported by the user's source search.
        if (_secondsFields < 2 || _hoursPerTickFields < 1)
        {
            throw new InvalidOperationException(
                $"SlowGameClock found too few required time constants (SecondsPerGameHour fields: {_secondsFields}; HoursPerTick fields: {_hoursPerTickFields}). " +
                "This client build may have changed. No time patches were installed.");
        }

        if (_gameHoursPerSecondFields == 0)
            log("SlowGameClock: no GameHoursPerSecond constant was found; this build may derive needs time from World.GameHours instead.");

        if (_corpseTicksFields == 0)
            log("SlowGameClock: no CorpseTicks constant was found. No precomputed corpse-tick threshold was rewritten.");

        MethodInfo transpiler = typeof(TimeConstantPatcher).GetMethod(
            nameof(Transpiler), BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new MissingMethodException(nameof(Transpiler));

        var harmonyTranspiler = new HarmonyMethod(transpiler);
        int patchedMethods = 0;
        int patchedSimulationMethods = 0;
        int patchedGameMethods = 0;
        int failedMethods = 0;

        foreach (Assembly assembly in engineAssemblies)
        {
            foreach (MethodBase method in EnumerateMethods(assembly))
            {
                if (!HasTargetLiteral(method))
                    continue;

                try
                {
                    harmony.Patch(method, transpiler: harmonyTranspiler);
                    patchedMethods++;

                    if (assembly.GetName().Name == "Meitou.Simulation")
                        patchedSimulationMethods++;
                    else
                        patchedGameMethods++;

                    log($"SlowGameClock patched: {FormatMethod(method)}");
                }
                catch (Exception ex)
                {
                    failedMethods++;
                    log($"SlowGameClock could not patch {FormatMethod(method)}: {ex.GetType().Name}: {ex.Message}");
                }
            }
        }

        if (patchedMethods == 0)
            throw new InvalidOperationException("SlowGameClock found the time fields but no compiled methods containing their values. No patches were installed.");

        log($"SlowGameClock enabled: {TimeMultiplier:0.##}x longer days. Patched {patchedMethods} methods " +
            $"(Simulation: {patchedSimulationMethods}; Game: {patchedGameMethods}; failed: {failedMethods}).");
        log("SlowGameClock scope: Meitou-owned assemblies only. Third-party code mods are not rewritten.");
        log("SlowGameClock visual timing: WaveSet.SecondsPerGameHour is scaled too, keeping water/foliage cycles at their previous real-time rate.");
    }

    private static void DiscoverTimeConstants(IEnumerable<Assembly> assemblies)
    {
        foreach (Assembly assembly in assemblies)
        {
            foreach (Type type in GetLoadableTypes(assembly))
            {
                foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly))
                {
                    if (!field.IsLiteral || field.IsInitOnly)
                        continue;

                    double factor;
                    switch (field.Name)
                    {
                        case "SecondsPerGameHour":
                            factor = TimeMultiplier;
                            _secondsFields++;
                            break;
                        case "HoursPerTick":
                            factor = 1.0 / TimeMultiplier;
                            _hoursPerTickFields++;
                            break;
                        case "GameHoursPerSecond":
                            factor = 1.0 / TimeMultiplier;
                            _gameHoursPerSecondFields++;
                            break;
                        case "CorpseTicks":
                            factor = TimeMultiplier;
                            _corpseTicksFields++;
                            break;
                        default:
                            continue;
                    }

                    object? raw = field.GetRawConstantValue();
                    if (raw is null)
                        continue;

                    AddReplacement(raw, factor, $"{type.FullName}.{field.Name}");
                }
            }
        }
    }

    private static void AddReplacement(object raw, double factor, string source)
    {
        switch (raw)
        {
            case double value:
                AddUnique(DoubleBits, BitConverter.DoubleToInt64Bits(value), BitConverter.DoubleToInt64Bits(value * factor), source);
                break;
            case float value:
                AddUnique(SingleBits, BitConverter.SingleToInt32Bits(value), BitConverter.SingleToInt32Bits((float)(value * factor)), source);
                break;
            case long value:
                AddUnique(Int64Values, value, checked((long)Math.Round(value * factor, MidpointRounding.AwayFromZero)), source);
                if (value >= int.MinValue && value <= int.MaxValue)
                {
                    long scaled = checked((long)Math.Round(value * factor, MidpointRounding.AwayFromZero));
                    if (scaled >= int.MinValue && scaled <= int.MaxValue)
                        AddUnique(Int32Values, (int)value, (int)scaled, source);
                }
                break;
            case int value:
                AddUnique(Int32Values, value, checked((int)Math.Round(value * factor, MidpointRounding.AwayFromZero)), source);
                break;
            default:
                _log?.Invoke($"SlowGameClock ignored unsupported constant type {raw.GetType().FullName} at {source}.");
                break;
        }
    }

    private static void AddUnique<TKey, TValue>(Dictionary<TKey, TValue> map, TKey oldValue, TValue newValue, string source)
        where TKey : notnull
    {
        if (map.TryGetValue(oldValue, out TValue? existing) && !EqualityComparer<TValue>.Default.Equals(existing, newValue))
            throw new InvalidOperationException($"Conflicting time-constant rewrites for {source}; refusing an ambiguous patch.");

        map[oldValue] = newValue;
    }

    private static IEnumerable<MethodBase> EnumerateMethods(Assembly assembly)
    {
        foreach (Type type in GetLoadableTypes(assembly))
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static |
                                       BindingFlags.Instance | BindingFlags.DeclaredOnly;

            MethodInfo[] methods;
            ConstructorInfo[] constructors;
            try
            {
                methods = type.GetMethods(flags);
                constructors = type.GetConstructors(flags);
            }
            catch
            {
                continue;
            }

            foreach (MethodInfo method in methods)
            {
                if (CanInspect(method))
                    yield return method;
            }

            foreach (ConstructorInfo constructor in constructors)
            {
                if (CanInspect(constructor))
                    yield return constructor;
            }

            ConstructorInfo? typeInitializer = type.TypeInitializer;
            if (typeInitializer is not null && CanInspect(typeInitializer))
                yield return typeInitializer;
        }
    }

    private static bool CanInspect(MethodBase method)
    {
        if (method.IsAbstract || method.ContainsGenericParameters)
            return false;

        try
        {
            return method.GetMethodBody()?.GetILAsByteArray() is { Length: > 0 };
        }
        catch
        {
            return false;
        }
    }

    private static bool HasTargetLiteral(MethodBase method)
    {
        byte[]? il;
        try { il = method.GetMethodBody()?.GetILAsByteArray(); }
        catch { return false; }
        if (il is null || il.Length == 0)
            return false;

        int position = 0;
        while (position < il.Length)
        {
            if (!TryReadOpCode(il, ref position, out OpCode opCode))
                return false;

            if (opCode == OpCodes.Ldc_R8)
            {
                if (position + 8 > il.Length) return false;
                long bits = BitConverter.ToInt64(il, position);
                if (DoubleBits.ContainsKey(bits)) return true;
            }
            else if (opCode == OpCodes.Ldc_R4)
            {
                if (position + 4 > il.Length) return false;
                int bits = BitConverter.ToInt32(il, position);
                if (SingleBits.ContainsKey(bits)) return true;
            }
            else if (opCode == OpCodes.Ldc_I8)
            {
                if (position + 8 > il.Length) return false;
                long value = BitConverter.ToInt64(il, position);
                if (Int64Values.ContainsKey(value)) return true;
            }
            else if (TryReadLdcI4(il, ref position, opCode, out int intValue))
            {
                if (Int32Values.ContainsKey(intValue)) return true;
                continue;
            }

            if (!SkipOperand(il, ref position, opCode))
                return false;
        }

        return false;
    }

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        int changedDouble = 0;
        int changedFloat = 0;
        int changedLong = 0;
        int changedInt = 0;

        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.opcode == OpCodes.Ldc_R8 && instruction.operand is double doubleValue &&
                DoubleBits.TryGetValue(BitConverter.DoubleToInt64Bits(doubleValue), out long newDoubleBits))
            {
                instruction.operand = BitConverter.Int64BitsToDouble(newDoubleBits);
                changedDouble++;
            }
            else if (instruction.opcode == OpCodes.Ldc_R4 && instruction.operand is float floatValue &&
                     SingleBits.TryGetValue(BitConverter.SingleToInt32Bits(floatValue), out int newFloatBits))
            {
                instruction.operand = BitConverter.Int32BitsToSingle(newFloatBits);
                changedFloat++;
            }
            else if (instruction.opcode == OpCodes.Ldc_I8 && instruction.operand is long longValue &&
                     Int64Values.TryGetValue(longValue, out long newLongValue))
            {
                instruction.operand = newLongValue;
                changedLong++;
            }
            else if (TryGetInstructionI4(instruction, out int oldIntValue) &&
                     Int32Values.TryGetValue(oldIntValue, out int newIntValue))
            {
                // Expand short ldc.i4 forms if needed; labels/exception blocks remain on this instruction.
                instruction.opcode = OpCodes.Ldc_I4;
                instruction.operand = newIntValue;
                changedInt++;
            }

            yield return instruction;
        }

        int total = changedDouble + changedFloat + changedLong + changedInt;
        if (total > 0)
        {
            _log?.Invoke($"SlowGameClock rewrote {total} time literal(s) in {FormatMethod(__originalMethod)} " +
                         $"(double {changedDouble}, float {changedFloat}, long {changedLong}, int {changedInt}).");
        }
    }

    private static bool TryGetInstructionI4(CodeInstruction instruction, out int value)
    {
        if (instruction.opcode == OpCodes.Ldc_I4 && instruction.operand is int i4)
        {
            value = i4;
            return true;
        }
        if (instruction.opcode == OpCodes.Ldc_I4_S)
        {
            value = Convert.ToSByte(instruction.operand);
            return true;
        }
        return TryGetMacroI4(instruction.opcode, out value);
    }

    private static bool TryReadLdcI4(byte[] il, ref int position, OpCode opcode, out int value)
    {
        value = 0;
        if (opcode == OpCodes.Ldc_I4)
        {
            if (position + 4 > il.Length) return false;
            value = BitConverter.ToInt32(il, position);
            position += 4;
            return true;
        }
        if (opcode == OpCodes.Ldc_I4_S)
        {
            if (position + 1 > il.Length) return false;
            value = unchecked((sbyte)il[position]);
            position += 1;
            return true;
        }
        return TryGetMacroI4(opcode, out value);
    }

    private static bool TryGetMacroI4(OpCode opcode, out int value)
    {
        if (opcode == OpCodes.Ldc_I4_M1) { value = -1; return true; }
        if (opcode == OpCodes.Ldc_I4_0) { value = 0; return true; }
        if (opcode == OpCodes.Ldc_I4_1) { value = 1; return true; }
        if (opcode == OpCodes.Ldc_I4_2) { value = 2; return true; }
        if (opcode == OpCodes.Ldc_I4_3) { value = 3; return true; }
        if (opcode == OpCodes.Ldc_I4_4) { value = 4; return true; }
        if (opcode == OpCodes.Ldc_I4_5) { value = 5; return true; }
        if (opcode == OpCodes.Ldc_I4_6) { value = 6; return true; }
        if (opcode == OpCodes.Ldc_I4_7) { value = 7; return true; }
        if (opcode == OpCodes.Ldc_I4_8) { value = 8; return true; }
        value = 0;
        return false;
    }

    private static bool TryReadOpCode(byte[] il, ref int position, out OpCode opcode)
    {
        opcode = default;
        if (position >= il.Length) return false;

        ushort key = il[position++];
        if (key == 0xFE)
        {
            if (position >= il.Length) return false;
            key = (ushort)(0xFE00 | il[position++]);
        }

        return OpCodeMap.TryGetValue(key, out opcode);
    }

    private static bool SkipOperand(byte[] il, ref int position, OpCode opcode)
    {
        int bytes;
        switch (opcode.OperandType)
        {
            case OperandType.InlineNone:
                return true;
            case OperandType.ShortInlineBrTarget:
            case OperandType.ShortInlineI:
            case OperandType.ShortInlineVar:
                bytes = 1;
                break;
            case OperandType.InlineVar:
                bytes = 2;
                break;
            case OperandType.InlineI:
            case OperandType.InlineBrTarget:
            case OperandType.InlineField:
            case OperandType.InlineMethod:
            case OperandType.InlineSig:
            case OperandType.InlineString:
            case OperandType.InlineTok:
            case OperandType.InlineType:
                bytes = 4;
                break;
            case OperandType.InlineI8:
            case OperandType.InlineR:
                bytes = 8;
                break;
            case OperandType.ShortInlineR:
                bytes = 4;
                break;
            case OperandType.InlineSwitch:
                if (position + 4 > il.Length) return false;
                int count = BitConverter.ToInt32(il, position);
                if (count < 0 || count > (il.Length - position - 4) / 4) return false;
                bytes = 4 + count * 4;
                break;
            default:
                return false;
        }

        if (position + bytes > il.Length) return false;
        position += bytes;
        return true;
    }

    private static Dictionary<ushort, OpCode> BuildOpCodeMap()
    {
        var map = new Dictionary<ushort, OpCode>();
        foreach (FieldInfo field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (field.GetValue(null) is OpCode opcode)
                map[unchecked((ushort)opcode.Value)] = opcode;
        }
        return map;
    }

    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try { return assembly.GetTypes(); }
        catch (ReflectionTypeLoadException ex) { return ex.Types.Where(t => t is not null).Cast<Type>(); }
        catch { return Array.Empty<Type>(); }
    }

    private static string FormatMethod(MethodBase method) =>
        $"{method.DeclaringType?.FullName ?? "<unknown>"}.{method.Name}";

    private static void ClearTables()
    {
        DoubleBits.Clear();
        SingleBits.Clear();
        Int64Values.Clear();
        Int32Values.Clear();
        _secondsFields = 0;
        _hoursPerTickFields = 0;
        _gameHoursPerSecondFields = 0;
        _corpseTicksFields = 0;
    }
}
