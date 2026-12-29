using Content.Arcane.Server.EntityCloner;
using Content.Arcane.Server.PdaMessenger;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Tests.DeviceNetwork;
using Content.Server.DeviceNetwork.Systems;
using Content.Shared.DeviceNetwork.Components;
using Content.Shared.NameIdentifier;

namespace Content.IntegrationTests.Tests._Arcane;

[TestFixture]
public sealed class EntityClonerTest : GameTest
{
    [TestPrototypes]
    private const string Prototypes = @"
- type: entity
  name: TestEntityClonerNetworkDevice
  id: TestEntityClonerNetworkDevice
  components:
  - type: DeviceNetwork
    transmitFrequency: 100
    receiveFrequency: 100
  - type: NameIdentifier
    group: CargoTelepads
  - type: PdaMessengerId
";

    [Test]
    public async Task ClonedEntityDoesNotUnregisterOriginalRegistrations()
    {
        await Pair.CreateTestMap();
        var server = Pair.Server;
        EntityUid original = default;
        EntityUid sender = default;
        EntityClonerSystem cloner = default!;
        DeviceNetworkSystem deviceNet = default!;
        DeviceNetworkTestSystem probe = default!;

        await server.WaitAssertion(() =>
        {
            cloner = SEntMan.System<EntityClonerSystem>();
            deviceNet = SEntMan.System<DeviceNetworkSystem>();
            probe = SEntMan.System<DeviceNetworkTestSystem>();
            original = SSpawnAtPosition("TestEntityClonerNetworkDevice", TestMap!.GridCoords);
            sender = SSpawnAtPosition("TestEntityClonerNetworkDevice", TestMap.GridCoords);
        });

        EntityUid clone = default;
        var originalAddress = string.Empty;
        var cloneAddress = string.Empty;
        var originalNameId = -1;
        var originalMessengerId = string.Empty;

        await server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<DeviceNetworkComponent>(original, out var originalDevice), Is.True);
            Assert.That(SEntMan.TryGetComponent<NameIdentifierComponent>(original, out var originalName), Is.True);
            Assert.That(SEntMan.TryGetComponent<PdaMessengerIdComponent>(original, out var originalMessenger), Is.True);
            Assert.That(originalDevice!.Address, Is.Not.Empty);
            Assert.That(originalName!.Identifier, Is.Not.EqualTo(-1));
            Assert.That(originalMessenger!.UserId, Is.Not.Null);
            Assert.That(deviceNet.IsDeviceConnected((original, originalDevice)), Is.True);

            originalAddress = originalDevice.Address;
            originalNameId = originalName.Identifier;
            originalMessengerId = originalMessenger.UserId!;

            Assert.That(cloner.TryClone(original, out clone), Is.True);
            Assert.That(SEntMan.TryGetComponent<DeviceNetworkComponent>(clone, out var cloneDevice), Is.True);
            Assert.That(SEntMan.TryGetComponent<NameIdentifierComponent>(clone, out var cloneName), Is.True);
            Assert.That(SEntMan.TryGetComponent<PdaMessengerIdComponent>(clone, out var cloneMessenger), Is.True);

            Assert.Multiple(() =>
            {
                Assert.That(cloneDevice!.Address, Is.Not.Empty);
                Assert.That(cloneDevice.Address, Is.Not.EqualTo(originalAddress));
                Assert.That(deviceNet.IsDeviceConnected((clone, cloneDevice)), Is.True);
                Assert.That(deviceNet.IsDeviceConnected((original, originalDevice)), Is.True);
                Assert.That(cloneName!.Identifier, Is.Not.EqualTo(-1));
                Assert.That(cloneName.Identifier, Is.Not.EqualTo(originalNameId));
                Assert.That(cloneMessenger!.UserId, Is.Not.Null);
                Assert.That(cloneMessenger.UserId, Is.Not.EqualTo(originalMessengerId));
            });

            cloneAddress = cloneDevice.Address;
        });

        await server.WaitAssertion(() => SEntMan.DeleteEntity(clone));

        await server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(clone), Is.True);
            Assert.That(SEntMan.TryGetComponent<DeviceNetworkComponent>(original, out var originalDevice), Is.True);

            Assert.Multiple(() =>
            {
                Assert.That(deviceNet.IsDeviceConnected((original, originalDevice)), Is.True);
                Assert.That(deviceNet.IsAddressPresent(originalDevice!.DeviceNetId, originalAddress), Is.True);
                Assert.That(deviceNet.IsAddressPresent(originalDevice.DeviceNetId, cloneAddress), Is.False);
            });

            var payload = new TestPayload("still registered", 1, true);
            deviceNet.SendPacket(sender, originalAddress, ref payload, 100);
            Assert.That(probe.LastPayload, Is.EqualTo(payload));
        });
    }
}
