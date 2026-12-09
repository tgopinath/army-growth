namespace ArmyGrowth
{
    /// <summary>
    /// Hand-built tracks used to verify mechanics until Phase 5 generates the 50 real levels.
    /// Finishing a track loads the next one; failing restarts the same one.
    /// </summary>
    public static class TestTracks
    {
        public static readonly System.Func<LevelDef>[] All =
        {
            GateGauntlet, CombatRange,
            () => BossArena(BossType.Brute, 3), () => BossArena(BossType.MechWalker, 4),
            () => BossArena(BossType.SiegeTank, 5), () => BossArena(BossType.Warlord, 6)
        };

        /// <summary>Phase 2: every gate type and all five weapons, in order.</summary>
        public static LevelDef GateGauntlet()
        {
            var d = new LevelDef { Number = 1, Name = "Gate Gauntlet", Biome = Biome.MilitaryBase, Length = 230f };
            var r = d.GateRows;
            r.Add(new GateRowDef(25f, GateDef.Left(GateOp.Add, 10), GateDef.Right(GateOp.Multiply, 2)));
            r.Add(new GateRowDef(45f, GateDef.Left(GateOp.Add, -8).AsShootable(), GateDef.Right(GateOp.Subtract, 5)));
            r.Add(new GateRowDef(65f, GateDef.Left(GateOp.Weapon, 0, WeaponType.Shotgun), GateDef.Right(GateOp.Firepower, 50)));
            r.Add(new GateRowDef(85f, GateDef.Left(GateOp.Add, -12).AsShootable(), GateDef.Right(GateOp.Divide, 2)));
            r.Add(new GateRowDef(105f, GateDef.Left(GateOp.Weapon, 0, WeaponType.MachineGun), GateDef.Right(GateOp.WeaponLevel, 1)));
            r.Add(new GateRowDef(125f, GateDef.Left(GateOp.Multiply, 3), GateDef.Right(GateOp.Add, 20)));
            r.Add(new GateRowDef(145f, GateDef.Left(GateOp.Weapon, 0, WeaponType.RocketLauncher), GateDef.Right(GateOp.Speed, 5)));
            r.Add(new GateRowDef(165f, GateDef.Left(GateOp.Add, -20).AsShootable(), GateDef.Right(GateOp.Add, -20).AsShootable()));
            r.Add(new GateRowDef(185f, GateDef.Left(GateOp.Weapon, 0, WeaponType.Laser), GateDef.Right(GateOp.Health, 1)));
            r.Add(new GateRowDef(205f, GateDef.Left(GateOp.Add, 25), GateDef.Right(GateOp.Subtract, 15)));
            return d;
        }

        /// <summary>Phase 3: each enemy type, every obstacle, recruits and a final horde.</summary>
        public static LevelDef CombatRange()
        {
            var d = new LevelDef { Number = 2, Name = "Combat Range", Biome = Biome.MilitaryBase, Length = 280f };
            d.GateRows.Add(new GateRowDef(18f, GateDef.Left(GateOp.Add, 15), GateDef.Right(GateOp.Multiply, 3)));
            d.Waves.Add(new WaveDef(38f, 0f, 8));                                   // grunts
            d.Recruits.Add(new RecruitDef(52f, -3f, 8));
            d.Obstacles.Add(ObstacleDef.Wall(64f, 2.6f, 15f, 4.6f));               // dodge left or shoot through
            d.Waves.Add(new WaveDef(78f, 1.5f, 4, fast: 10));                       // runners
            d.GateRows.Add(new GateRowDef(92f, GateDef.Left(GateOp.Weapon, 0, WeaponType.MachineGun), GateDef.Right(GateOp.Add, 20)));
            d.Obstacles.Add(ObstacleDef.Saw(108f, 0f, 3.6f, 3f));
            d.Obstacles.Add(ObstacleDef.Barrel(124f, -3f));
            d.Obstacles.Add(ObstacleDef.Barrel(124.5f, -1.5f));
            d.Waves.Add(new WaveDef(128f, -2f, 10));                                // blow the barrels into them
            d.GateRows.Add(new GateRowDef(142f, GateDef.Left(GateOp.Multiply, 2), GateDef.Right(GateOp.Health, 1)));
            d.Waves.Add(new WaveDef(160f, 0f, 6, heavy: 3));                        // heavies shoot back
            d.Recruits.Add(new RecruitDef(175f, 3f, 12));
            d.GateRows.Add(new GateRowDef(188f, GateDef.Left(GateOp.Weapon, 0, WeaponType.RocketLauncher), GateDef.Right(GateOp.Firepower, 50)));
            d.Waves.Add(new WaveDef(205f, 0f, 6, armoured: 6));                     // armour: rockets pierce it
            d.Obstacles.Add(ObstacleDef.Wall(222f, -2.5f, 25f, 5f));
            d.Obstacles.Add(ObstacleDef.Saw(236f, 0f, 2.5f, 4f));
            d.FinalHorde = new WaveDef(266f, 0f, 30, fast: 10, heavy: 3, armoured: 5) { Spread = 0.8f };
            return d;
        }

        /// <summary>Phase 3: short build-up then a boss arena.</summary>
        public static LevelDef BossArena(BossType boss, int number)
        {
            var d = new LevelDef
            {
                Number = number, Name = GameConfig.BossName(boss) + " Arena", Biome = Biome.MilitaryBase, Length = 150f,
                Boss = new BossDef(boss, boss == BossType.Warlord ? 1400f : 900f)
            };
            d.GateRows.Add(new GateRowDef(20f, GateDef.Left(GateOp.Add, 20), GateDef.Right(GateOp.Multiply, 3)));
            d.Recruits.Add(new RecruitDef(35f, 0f, 15));
            d.GateRows.Add(new GateRowDef(50f, GateDef.Left(GateOp.Multiply, 2), GateDef.Right(GateOp.Add, 25)));
            d.Waves.Add(new WaveDef(68f, 0f, 10, fast: 4));
            d.GateRows.Add(new GateRowDef(85f, GateDef.Left(GateOp.Weapon, 0, boss == BossType.SiegeTank ? WeaponType.RocketLauncher : WeaponType.MachineGun),
                GateDef.Right(GateOp.Multiply, 2)));
            d.GateRows.Add(new GateRowDef(110f, GateDef.Left(GateOp.Firepower, 50), GateDef.Right(GateOp.Health, 1)));
            d.GateRows.Add(new GateRowDef(130f, GateDef.Left(GateOp.Add, 30), GateDef.Right(GateOp.WeaponLevel, 2)));
            return d;
        }
    }
}
