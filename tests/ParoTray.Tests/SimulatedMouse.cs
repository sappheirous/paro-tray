using System;
using System.IO;
using NUnit.Framework;

namespace ParoTray.Tests;

internal sealed class SimulatedMouse
{
    internal byte[] Sensor = new byte[20];

    internal byte[] Stages = { 0x03, 0x20, 0x03, 0x20 };

    internal bool BadLength = false;

    internal int Writes = 0;

    internal byte Profile = 2;

    internal int[] Sleep = { 0, 60, 600, 30 };

    internal byte[] Debounce = { 0, 5, 0, 3 };

    private int lag = 0;

    private byte pending = 0;

    internal bool WrongProfile;

    internal bool LoseAcknowledgement;

    internal bool IgnoreWrites;

    internal SimulatedMouse()
    {
        Sensor[0] = 0x10;
        Sensor[8] = 0x87;
        Sensor[2] = 1;
    }

    internal byte[] Exchange(byte[] request)
    {
        Assert.That(request.Length == 65 && request[0] == 0 && request[3] == 2);
        byte[] reply = (byte[])request.Clone();
        reply[1] = 0xa1;
        if (request[5] == 0)
        {
            if (request[6] == 0x85)
            {
                Assert.That(request[4] == 1 && request[7] == 0);
                if (pending != 0 && lag-- == 0)
                {
                    Profile = pending;
                    pending = 0;
                }
                reply[7] = Profile;
            }
            else if (request[6] == 5)
            {
                Assert.That(request[4] == 1 && request[7] >= 1 && request[7] <= 3 && request[8] == 0);
                pending = request[7];
                lag = 1;
                Writes++;
            }
            else if ((request[6] & 127) == 8)
            {
                Assert.That(request[4] == 2 && request[7] == Profile);
                if (request[6] == 0x88)
                {
                    reply[8] = Debounce[Profile];
                }
                else
                {
                    Assert.That(request[8] <= 15);
                    Writes++;
                    if (!IgnoreWrites)
                    {
                        Debounce[Profile] = request[8];
                    }
                }
            }
            else
            {
                Assert.That(request[4] == 3 && request[7] == Profile);
                if (request[6] == 7)
                {
                    Writes++;
                    Sleep[Profile] = (request[8] << 8) | request[9];
                }
                else
                {
                    Assert.That(request[6] == 0x87);
                    reply[8] = (byte)(Sleep[Profile] >> 8);
                    reply[9] = (byte)(Sleep[Profile] & 255);
                }
            }
        }
        else if (request[5] == 1 && (request[6] & 127) == 1)
        {
            Assert.That(request[7] == Profile);
            if (request[6] == 0x81)
            {
                Assert.That(request[4] == 10 && request[8] == 6);
                reply[4] = (byte)(Stages.Length + (BadLength ? 1 : 2));
                reply[8] = (byte)(Stages.Length / 4);
                Array.Copy(Stages, 0, reply, 9, Stages.Length);
            }
            else
            {
                Assert.That(request[4] == 26 && request[8] * 4 == Stages.Length);
                Writes++;
                if (!IgnoreWrites)
                {
                    Array.Copy(request, 9, Stages, 0, Stages.Length);
                }

                for (int i = 9 + Stages.Length; i < 65; i++)
                {
                    Assert.That(request[i] == 0);
                }

                if (LoseAcknowledgement)
                {
                    throw new IOException();
                }
            }
        }
        else
        {
            Assert.That(request[5] == 1 && request[4] == 2 && request[7] == Profile);
            int key = request[6] & 127;
            if (request[6] >= 128)
            {
                if (WrongProfile)
                {
                    reply[7]++;
                }

                reply[8] = Sensor[key];
            }
            else
            {
                Writes++;
                if (key == 19 && request[8] == 1)
                {
                    Assert.That(Sensor[11] == 1);
                }

                if (key == 11 && request[8] == 0)
                {
                    Assert.That(Sensor[19] == 0);
                }

                if (!IgnoreWrites)
                {
                    Sensor[key] = request[8];
                }

                if (LoseAcknowledgement)
                {
                    throw new IOException();
                }
            }
        }

        return reply;
    }
}
