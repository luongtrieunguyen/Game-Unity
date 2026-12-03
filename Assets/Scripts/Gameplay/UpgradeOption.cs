using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeonSurvivor
{
    public enum UpgradeId
    {
        RapidPulse,
        SplitShot,
        PowerCore,
        SwiftThrusters,
        GravityMagnet,
        VitalRepair
    }

    public class UpgradeOption
    {
        public UpgradeId Id { get; }
        public string Title { get; }
        public string Description { get; }
        public Color Accent { get; }
        private readonly Action<PlayerController> _apply;

        public UpgradeOption(UpgradeId id, string title, string description, Color accent, Action<PlayerController> apply)
        {
            Id = id;
            Title = title;
            Description = description;
            Accent = accent;
            _apply = apply;
        }

        public void Apply(PlayerController player)
        {
            _apply?.Invoke(player);
        }
    }

    public static class UpgradeCatalog
    {
        private static readonly UpgradeOption[] AllOptions =
        {
            new UpgradeOption(
                UpgradeId.RapidPulse,
                "Rapid Pulse",
                "+25% Attack Speed",
                Palette.PlayerPrimary,
                p => p.MultiplyFireRate(1.25f)
            ),
            new UpgradeOption(
                UpgradeId.SplitShot,
                "Split Array",
                "+1 Projectile per Volley",
                Palette.AccentGold,
                p => p.AddProjectiles(1)
            ),
            new UpgradeOption(
                UpgradeId.PowerCore,
                "Power Core",
                "+35% Projectile Damage",
                Palette.EnemyChaser,
                p => p.MultiplyDamage(1.35f)
            ),
            new UpgradeOption(
                UpgradeId.SwiftThrusters,
                "Swift Thrusters",
                "+15% Move Speed & Faster Dash",
                Palette.PlayerSecondary,
                p => p.BoostMobility(1.15f)
            ),
            new UpgradeOption(
                UpgradeId.GravityMagnet,
                "Gravity Magnet",
                "+50% XP Pickup Radius",
                Palette.ExpGem,
                p => p.MultiplyMagnetRadius(1.5f)
            ),
            new UpgradeOption(
                UpgradeId.VitalRepair,
                "Hull Restore",
                "+1 Max HP & Heal 2 HP",
                Palette.EnemyDasher,
                p => p.UpgradeHealth(1, 2)
            )
        };

        public static List<UpgradeOption> PickChoices(int count)
        {
            var pool = new List<UpgradeOption>(AllOptions);
            var picked = new List<UpgradeOption>(count);

            for (int i = 0; i < count && pool.Count > 0; i++)
            {
                int index = UnityEngine.Random.Range(0, pool.Count);
                picked.Add(pool[index]);
                pool.RemoveAt(index);
            }

            return picked;
        }
    }
}
