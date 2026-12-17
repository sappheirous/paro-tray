using System;
using System.IO;

namespace ParoTray.Device;

// Each stage is a pair of big-endian 16-bit values. Keep both axes together
// so a change can be checked against the entire original table.
internal sealed class DpiTable
{
    internal const int MaxStages = 6;
    internal const int Min = 100;
    internal const int Max = 30000;
    internal const int Step = 50;
    internal readonly int Stage;
    internal readonly bool Split;
    private readonly int[] pairs;
    internal int Count => pairs.Length;
    internal int Current => At(Stage);

    internal int At(int stage) => pairs[stage - 1];

    internal static int X(int pair) => pair >> 16;

    internal static int Y(int pair) => pair & 65535;

    internal static bool Valid(int dpi) => dpi >= Min && dpi <= Max && dpi % Step == 0;

    internal static int Pair(int x, int y)
    {
        if (!Valid(x))
        {
            throw new ArgumentOutOfRangeException(nameof(x));
        }

        if (!Valid(y))
        {
            throw new ArgumentOutOfRangeException(nameof(y));
        }

        return (x << 16) | y;
    }

    internal static string Label(int pair) =>
        X(pair) == Y(pair) ? X(pair).ToString() : X(pair) + " × " + Y(pair);

    internal DpiTable(int stage, bool split, params int[] values)
    {
        if (stage < 1 || stage > values.Length || values.Length > MaxStages)
        {
            throw new InvalidDataException("Invalid DPI stage.");
        }

        Stage = stage;
        Split = split;
        pairs = (int[])values.Clone();
        foreach (int pair in pairs)
        {
            if (!Valid(X(pair)) || !Valid(Y(pair)))
            {
                throw new InvalidDataException("Invalid DPI value.");
            }
        }
    }

    internal bool Same(DpiTable other)
    {
        if (other == null || Stage != other.Stage || Split != other.Split || Count != other.Count)
        {
            return false;
        }

        for (int i = 0; i < Count; i++)
        {
            if (pairs[i] != other.pairs[i])
            {
                return false;
            }
        }

        return true;
    }

    internal DpiTable Change(Setting key, int value)
    {
        if (key == Setting.Stage)
        {
            return new DpiTable(value, Split, pairs);
        }

        if (key != Setting.Dpi || (!Split && X(value) != Y(value)))
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        int[] updated = (int[])pairs.Clone();
        updated[Stage - 1] = Pair(X(value), Y(value));
        return new DpiTable(Stage, Split, updated);
    }

    internal static DpiTable Parse(byte[] report, byte stage, byte split)
    {
        int count = report[8];
        if (count < 1 || count > MaxStages || report[4] != 2 + count * 4 || split > 1)
        {
            throw new InvalidDataException("Unexpected DPI table.");
        }

        int[] values = new int[count];
        for (int i = 0; i < count; i++)
        {
            int p = 9 + 4 * i;
            values[i] = (report[p] << 24) | (report[p + 1] << 16) | (report[p + 2] << 8) | report[p + 3];
        }

        return new DpiTable(stage, split == 1, values);
    }

    internal void Fill(byte[] request)
    {
        request[4] = 2 + MaxStages * 4;
        request[8] = (byte)Count;
        for (int i = 0; i < Count; i++)
        {
            for (int b = 0; b < 4; b++)
            {
                request[9 + 4 * i + b] = (byte)((pairs[i] >> (24 - 8 * b)) & 255);
            }
        }
    }
}
