using System.Collections.Generic;
using TNDrop.Core;
using TNDrop.Platform;
using Xunit;

namespace TNDrop.Tests;

public class GlobalHotKeyTests
{
    private sealed class Fake
    {
        public readonly List<(uint Mod, uint Vk)> Registers = new();
        public int Unregisters;
        public readonly Queue<int> RegisterResults = new();
        public bool UnregisterResult = true;

        public GlobalHotKey Create() => new(
            (m, v) => { Registers.Add((m, v)); return RegisterResults.Count > 0 ? RegisterResults.Dequeue() : 0; },
            () => { Unregisters++; return UnregisterResult; });
    }

    [Fact]
    public void Resolve_MapsPresets()
    {
        Assert.Null(HotKeyMap.Resolve(ShelfHotKey.Off));
        Assert.Equal((0x2u | 0x4u | 0x4000u, 0x58u), HotKeyMap.Resolve(ShelfHotKey.CtrlShiftX));
        Assert.Equal((0x2u | 0x1u | 0x4000u, 0x58u), HotKeyMap.Resolve(ShelfHotKey.CtrlAltX));
    }

    [Fact]
    public void SetKey_Registers()
    {
        var f = new Fake();
        using var hk = f.Create();
        Assert.Equal(HotKeyRegistration.Registered, hk.SetKey(ShelfHotKey.CtrlShiftX));
        Assert.Equal(HotKeyRegistration.Registered, hk.Current);
        Assert.Single(f.Registers);
    }

    [Fact]
    public void SetKey_InUse()
    {
        var f = new Fake();
        f.RegisterResults.Enqueue(1409);
        using var hk = f.Create();
        Assert.Equal(HotKeyRegistration.InUse, hk.SetKey(ShelfHotKey.CtrlShiftX));
    }

    [Fact]
    public void SetKey_OtherError()
    {
        var f = new Fake();
        f.RegisterResults.Enqueue(5);
        using var hk = f.Create();
        Assert.Equal(HotKeyRegistration.Failed, hk.SetKey(ShelfHotKey.CtrlShiftX));
    }

    [Fact]
    public void SetKey_Off_UnregistersAndRegistersNothing()
    {
        var f = new Fake();
        using var hk = f.Create();
        hk.SetKey(ShelfHotKey.CtrlShiftX);
        Assert.Equal(HotKeyRegistration.Off, hk.SetKey(ShelfHotKey.Off));
        Assert.Equal(1, f.Unregisters);
        Assert.Single(f.Registers);
        Assert.Equal(HotKeyRegistration.Off, hk.Current);
    }

    [Fact]
    public void SetKey_NewKeyFails_OldKeyIsNotKept()
    {
        var f = new Fake();
        f.RegisterResults.Enqueue(0);
        f.RegisterResults.Enqueue(1409);
        using var hk = f.Create();
        hk.SetKey(ShelfHotKey.CtrlShiftX);
        Assert.Equal(HotKeyRegistration.InUse, hk.SetKey(ShelfHotKey.CtrlAltX));
        Assert.Equal(1, f.Unregisters);
        Assert.Equal(2, f.Registers.Count);
        Assert.Equal(HotKeyRegistration.InUse, hk.Current);
    }

    [Fact]
    public void SetKey_SameKeyAgain_RetriesRegistration()
    {
        var f = new Fake();
        f.RegisterResults.Enqueue(1409);
        f.RegisterResults.Enqueue(0);
        using var hk = f.Create();
        Assert.Equal(HotKeyRegistration.InUse, hk.SetKey(ShelfHotKey.CtrlShiftX));
        Assert.Equal(HotKeyRegistration.Registered, hk.SetKey(ShelfHotKey.CtrlShiftX));
        Assert.Equal(2, f.Registers.Count);
    }

    [Fact]
    public void SetKey_UnregisterFails_StillRegistersNew()
    {
        var f = new Fake();
        using var hk = f.Create();
        hk.SetKey(ShelfHotKey.CtrlShiftX);
        f.UnregisterResult = false;
        Assert.Equal(HotKeyRegistration.Registered, hk.SetKey(ShelfHotKey.CtrlAltX));
        Assert.Equal(2, f.Registers.Count);
    }

    [Fact]
    public void Dispose_Twice_UnregistersOnce()
    {
        var f = new Fake();
        var hk = f.Create();
        hk.SetKey(ShelfHotKey.CtrlShiftX);
        hk.Dispose();
        hk.Dispose();
        Assert.Equal(1, f.Unregisters);
    }
}
