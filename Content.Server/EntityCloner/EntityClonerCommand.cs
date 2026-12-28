using Content.Server.Administration;
using Content.Shared.Administration;
using Robust.Shared.Console;
using Robust.Shared.GameObjects;

namespace Content.Server.EntityCloner;

/// <summary>
/// Админ-команда: клонирует сущность по UID рядом с персонажем.
/// Называется cloneitem, потому что команда clone в Arcane уже занята Toolshed-командой клонирования гуманоидов.
/// </summary>
[AdminCommand(AdminFlags.Spawn)]
public sealed class EntityClonerCommand : IConsoleCommand
{
    [Dependency] private readonly IEntityManager _entities = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    public string Command => "cloneitem";
    public string Description => "Клонирует сущность по UID рядом с вами.";
    public string Help => "Использование: cloneitem <uid> — клонировать сущность с указанным UID.";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 1)
        {
            shell.WriteError(Help);
            return;
        }

        if (shell.Player?.AttachedEntity is not { } player)
        {
            shell.WriteError("Команду можно выполнить только от лица персонажа.");
            return;
        }

        if (!NetEntity.TryParse(args[0], out var netEntity)
            || !_entities.TryGetEntity(netEntity, out var targetUid)
            || targetUid is not { } target)
        {
            shell.WriteError($"Сущность с UID {args[0]} не найдена.");
            return;
        }

        if (target == player)
        {
            shell.WriteError("Нельзя клонировать самого себя.");
            return;
        }

        var clonerSystem = _entities.System<EntityClonerSystem>();
        if (clonerSystem.IsCloneRestricted(target))
        {
            shell.WriteError("Эту сущность нельзя клонировать.");
            return;
        }

        if (!clonerSystem.TryClone(target, out var clone))
        {
            shell.WriteError("Не удалось склонировать сущность.");
            return;
        }

        _transform.SetCoordinates(clone, _transform.GetMoverCoordinates(player));
        shell.WriteLine($"Сущность склонирована (UID клона: {_entities.GetNetEntity(clone)}).");
    }
}
