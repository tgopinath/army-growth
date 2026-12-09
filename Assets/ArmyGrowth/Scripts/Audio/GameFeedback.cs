namespace ArmyGrowth
{
    /// <summary>
    /// Turns level events into sound and vibration. Kept apart from LevelRunner so gameplay code has
    /// no audio dependency (and stays testable); GameManager attaches one per level.
    /// </summary>
    public static class GameFeedback
    {
        public static void Attach(LevelRunner r, AudioManager audio)
        {
            r.Army.Fired += (p, w) => audio.Play(AudioManager.WeaponSound(w));
            r.Army.SoldierDied += p =>
            {
                audio.Play(Sfx.SoldierDie);
                Haptics.Light();
            };
            r.Projectiles.Impact += (p, splash, c) => { if (splash <= 0f) audio.Play(Sfx.Hit, 1f, 0.15f); };
            r.Explosion += (p, radius) =>
            {
                audio.Play(radius > 2.6f ? Sfx.BigExplosion : Sfx.Explosion);
                if (radius > 1.5f) Haptics.Medium();
            };
            r.EnemyDied += (p, t) => audio.Play(Sfx.EnemyDie, t == EnemyType.Heavy ? 1.2f : 1f, 0.12f);
            r.Gates.Applied += (g, delta, at) =>
            {
                if (GateMath.IsPowerUp(g.Def.Op)) audio.Play(Sfx.PowerUp);
                else audio.Play(g.Beneficial ? Sfx.GateGood : Sfx.GateBad);
                Haptics.Light();
            };
            r.Recruits.Joined += (n, p) => audio.Play(Sfx.Recruit);
            r.RunwayTileReached += m => audio.Play(Sfx.Star, 1f, 0f);
            if (r.Boss != null)
            {
                r.Boss.AttackStarted += a =>
                {
                    if (a == Boss.Attack.Summon || a == Boss.Attack.Shield) audio.Play(Sfx.BossRoar);
                    else audio.Play(Sfx.Warning);
                    if (a == Boss.Attack.Shield) audio.Play(Sfx.Shield);
                };
            }
            r.ShakeRequested += amount => { if (amount >= 0.6f) Haptics.Heavy(); };
        }
    }
}
