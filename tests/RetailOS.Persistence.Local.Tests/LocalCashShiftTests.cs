using Microsoft.VisualStudio.TestTools.UnitTesting;
using RetailOS.Application.Identity;
using RetailOS.Application.Sales;
using RetailOS.Persistence.Local.Identity;
using RetailOS.Persistence.Local.Sales;

namespace RetailOS.Persistence.Local.Tests;

[TestClass]
public sealed class LocalCashShiftTests
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "RetailOS-shift-" + Guid.NewGuid().ToString("N"));
    private const string Password = "synthetic shift owner passphrase";
    /// <summary>Removes temporary test data.</summary>
    [TestCleanup] public void Cleanup() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    /// <summary>Verifies persistence of a cash shift and rejection of duplicate openings and negative cash balance.</summary>
    [TestMethod]
    public async Task ShiftSurvivesRestartAndPreventsDuplicateOpenAndNegativeDrawer()
    {
        var identity = new LocalIdentityStore(Path.Combine(folder, "identity.db"));
        await identity.InitializeAsync();
        await identity.ProvisionAsync(new("Demo", "Sucursal", "owner", Password));
        var token = (await identity.LoginAsync("owner", Password)).Session!.Token;
        var path = Path.Combine(folder, "store.db");
        var store = new LocalStore(path);
        await store.InitializeAsync();
        var service = new CashShiftService(identity, new LocalCashShifts(store));
        var shiftId = Guid.NewGuid();
        Assert.AreEqual(CashShiftStatus.Success, (await service.OpenAsync(token, shiftId, 500m)).Status);
        Assert.AreEqual(CashShiftStatus.AlreadyRecorded, (await service.OpenAsync(token, shiftId, 500m)).Status);
        Assert.AreEqual(CashShiftStatus.Conflict, (await service.OpenAsync(token, shiftId, 501m)).Status);
        Assert.AreEqual(CashShiftStatus.Conflict, (await service.OpenAsync(token, Guid.NewGuid(), 500m)).Status);
        var reopened = new LocalStore(path);
        await reopened.InitializeAsync();
        service = new CashShiftService(identity, new LocalCashShifts(reopened));
        Assert.AreEqual(shiftId, (await service.CurrentAsync(token)).Value!.Id);
        var entry = new DrawerMovementCommand(Guid.NewGuid(), shiftId, 50m, "Cambio adicional");
        Assert.AreEqual(CashShiftStatus.Success, (await service.MoveAsync(token, entry)).Status);
        Assert.AreEqual(CashShiftStatus.AlreadyRecorded, (await service.MoveAsync(token, entry)).Status);
        Assert.AreEqual(CashShiftStatus.Conflict, (await service.MoveAsync(token, entry with { Delta = 51m })).Status);
        Assert.AreEqual(CashShiftStatus.InsufficientCash, (await service.MoveAsync(token, new(Guid.NewGuid(), shiftId, -551m, "Retiro"))).Status);
        Assert.AreEqual(CashShiftStatus.Success, (await service.MoveAsync(token, new(Guid.NewGuid(), shiftId, -100m, "Retiro"))).Status);
        var cut = await service.CloseAsync(token, shiftId, 449.50m);
        Assert.AreEqual(CashShiftStatus.Success, cut.Status);
        Assert.AreEqual(450m, cut.Value!.Expected);
        Assert.AreEqual(-.50m, cut.Value.Difference);
        Assert.AreEqual(CashShiftStatus.AlreadyRecorded, (await service.CloseAsync(token, shiftId, 449.50m)).Status);
        Assert.AreEqual(CashShiftStatus.Conflict, (await service.CloseAsync(token, shiftId, 450m)).Status);
        Assert.AreEqual(CashShiftStatus.NotFound, (await service.CurrentAsync(token)).Status);
        Assert.AreEqual(CashShiftStatus.Conflict, (await service.MoveAsync(token, new(Guid.NewGuid(), shiftId, 1, "Otro"))).Status);
    }

    /// <summary>Verifies: Session And Actor Are Required For Drawer Operations.</summary>
    [TestMethod]
    public async Task SessionAndActorAreRequiredForDrawerOperations()
    {
        var identity = new LocalIdentityStore(Path.Combine(folder, "identity.db"));
        await identity.InitializeAsync();
        await identity.ProvisionAsync(new("Demo", "Sucursal", "owner", Password));
        var token = (await identity.LoginAsync("owner", Password)).Session!.Token;
        var store = new LocalStore(Path.Combine(folder, "store.db"));
        await store.InitializeAsync();
        var service = new CashShiftService(identity, new LocalCashShifts(store));
        Assert.AreEqual(CashShiftStatus.Denied, (await service.OpenAsync("invalid", Guid.NewGuid(), 100)).Status);
        Assert.AreEqual(CashShiftStatus.Invalid, (await service.OpenAsync(token, Guid.NewGuid(), -.01m)).Status);
        var id = Guid.NewGuid();
        Assert.AreEqual(CashShiftStatus.Success, (await service.OpenAsync(token, id, 100)).Status);
        await identity.CreateUserAsync(token, new("cashier", Password, LocalRole.Cashier));
        var cashier = (await identity.LoginAsync("cashier", Password)).Session!.Token;
        Assert.AreEqual(CashShiftStatus.Denied, (await service.CloseAsync(cashier, id, 100)).Status);
        Assert.AreEqual(CashShiftStatus.Denied, (await service.MoveAsync(cashier, new(Guid.NewGuid(), id, -1, "Retiro"))).Status);
        Assert.AreEqual(CashShiftStatus.Denied, (await service.CurrentAsync(cashier)).Status);
    }
}
