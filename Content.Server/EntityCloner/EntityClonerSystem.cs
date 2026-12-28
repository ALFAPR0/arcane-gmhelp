using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Content.Server.Administration.Managers;
using Content.Server.EntityCloner.Components;
using Content.Shared.Administration;
using Content.Shared.Interaction;
using Content.Shared.Mind.Components;
using Content.Shared.Popups;
using Content.Shared.Timing.Components;
using Content.Shared.Timing.Systems;
using Robust.Shared.EntitySerialization;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;
using Robust.Shared.Map.Components;
using Robust.Shared.Serialization;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Content.Server.EntityCloner;

/// <summary>
/// Клонирует предмет через сериализацию сущности в YAML и загрузку как новой сущности.
/// Переносятся сериализуемые компоненты, включая добавленные в рантайме, и изменённые поля с [DataField].
/// Компоненты, исключённые из YAML через [UnsavedComponent], не сохраняются.
/// </summary>
public sealed partial class EntityClonerSystem : EntitySystem
{
    [Dependency] private IAdminManager _adminManager = default!;
    [Dependency] private IDependencyCollection _dependencies = default!;
    [Dependency] private MapLoaderSystem _mapLoader = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EntityClonerComponent, AfterInteractEvent>(OnAfterInteract);
    }

    private void OnAfterInteract(Entity<EntityClonerComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (target == ent.Owner)
            return;

        if (!_adminManager.HasAdminFlag(args.User, AdminFlags.Spawn))
        {
            _popup.PopupEntity(Loc.GetString("entity-cloner-popup-no-permission"), ent.Owner, args.User);
            return;
        }

        if (TryComp(ent.Owner, out UseDelayComponent? useDelay) && _useDelay.IsDelayed((ent.Owner, useDelay)))
            return;

        // Карты, сетки и сущности с разумом (игроки/мобы) не клонируем.
        if (IsCloneRestricted(target))
        {
            _popup.PopupEntity(Loc.GetString("entity-cloner-popup-restricted"), ent.Owner, args.User);
            return;
        }

        if (!TryClone(target, out var clone))
        {
            _popup.PopupEntity(Loc.GetString("entity-cloner-popup-failed"), ent.Owner, args.User);
            return;
        }

        // Клон загружается в null-space — переносим его к пользователю.
        var coords = _transform.GetMoverCoordinates(args.User);
        _transform.SetCoordinates(clone, coords);

        args.Handled = true;
        _popup.PopupEntity(Loc.GetString("entity-cloner-popup-success"), clone, args.User);

        if (useDelay != null)
            _useDelay.TryResetDelay((ent.Owner, useDelay));

        if (ent.Comp.DeleteOriginal)
            QueueDel(target);

        if (ent.Comp.DeleteSelf)
            QueueDel(ent.Owner);
    }

    /// <summary>
    /// Запрещено ли клонировать сущность: карты, сетки и сущности с разумом (игроки/мобы).
    /// Проверяются также все вложенные потомки, которые сериализуются вместе с целью.
    /// </summary>
    public bool IsCloneRestricted(EntityUid target)
    {
        var pending = new Stack<EntityUid>();
        pending.Push(target);

        while (pending.Count > 0)
        {
            var uid = pending.Pop();

            if (HasComp<MapComponent>(uid)
                || HasComp<MapGridComponent>(uid)
                || HasComp<MindContainerComponent>(uid))
            {
                return true;
            }

            if (!TryComp(uid, out TransformComponent? xform))
                continue;

            using var children = xform.ChildEnumerator;
            while (children.MoveNext(out var child))
                pending.Push(child);
        }

        return false;
    }

    /// <summary>
    /// Сериализует сущность и загружает её копию в null-space. Клон получает новый EntityUid.
    /// </summary>
    public bool TryClone(EntityUid target, out EntityUid clone)
    {
        clone = EntityUid.Invalid;

        string yaml;
        try
        {
            // Используем EntitySerializer напрямую, а не MapLoaderSystem.TrySaveEntity:
            // тот поднимает глобальный BeforeSerializationEvent для всей карты цели,
            // из-за чего срабатывают хуки сохранения карты и меняют посторонние сущности.
            var options = SerializationOptions.Default with
            {
                Category = FileCategory.Entity,
            };

            var serializer = new EntitySerializer(_dependencies, options);
            serializer.SerializeEntityRecursive(target);
            if (serializer.GetCategory() != FileCategory.Entity)
            {
                Log.Error($"EntityCloner: не удалось сериализовать {ToPrettyString(target)} как отдельную сущность");
                return false;
            }

            var data = serializer.Write();
            var document = new YamlDocument(data.ToYaml());
            var stream = new YamlStream { document };
            using var writer = new StringWriter(CultureInfo.InvariantCulture);
            stream.Save(new YamlMappingFix(new Emitter(writer)), false);
            yaml = writer.ToString();
        }
        catch (Exception e)
        {
            Log.Error($"EntityCloner: не удалось сериализовать {ToPrettyString(target)}: {e}");
            return false;
        }

        using var reader = new StringReader(yaml);
        try
        {
            if (!_mapLoader.TryLoadEntity(reader, "EntityCloner", out var loaded) || loaded is not { } cloneEnt)
                return false;

            clone = cloneEnt.Owner;
            return true;
        }
        catch (Exception e)
        {
            Log.Error($"EntityCloner: не удалось загрузить копию {ToPrettyString(target)}: {e}");
            return false;
        }
    }
}
