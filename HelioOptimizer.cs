using System;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics.Light;
using Terraria.ModLoader;

namespace HelioOptimizer
{
    public class HelioOptimizer : Mod
    {
    }

    public class DamageTracker : GlobalNPC
    {
        public override void OnHitByItem(NPC npc, Player player, Item item, NPC.HitInfo hit, int damageDone)
        {
            if (damageDone > 0 && npc != null)
            {
                HelioSystem.RecordDamage(damageDone);
            }
        }

        public override void OnHitByProjectile(NPC npc, Projectile projectile, NPC.HitInfo hit, int damageDone)
        {
            if (damageDone > 0 && npc != null)
            {
                HelioSystem.RecordDamage(damageDone);
            }
        }
    }

    public class HelioSystem : ModSystem
    {
        private int _boostHoldTimer;
        private int _scanTickCounter;
        private bool _wasPaused;

        private static readonly Stopwatch _fpsStopwatch = Stopwatch.StartNew();
        private static int _frameCounter;
        private static int _currentFps;

        private static long _prevTotalDmg;
        private static int _lastHitDmg;
        private static int _dmgHideTimer;

        public static void RecordDamage(int damage)
        {
            if (_dmgHideTimer <= 0)
            {
                _prevTotalDmg = 0;
                _lastHitDmg = damage;
            }
            else
            {
                _prevTotalDmg += _lastHitDmg;
                _lastHitDmg = damage;
            }

            _dmgHideTimer = 180;
        }

        public override void PreUpdateDusts()
        {
            int activeDustCount = 0;
            for (int i = 0; i < Main.maxDust; i++)
            {
                Dust d = Main.dust[i];
                if (d != null && d.active)
                {
                    activeDustCount++;
                    if (activeDustCount > 150)
                    {
                        d.active = false;
                    }
                }
            }
        }

        public override void PostUpdateEverything()
        {
            if (Main.dedServ)
                return;

            _scanTickCounter++;

            if (_scanTickCounter % 2 == 0)
            {
                for (int i = 0; i < Main.maxCombatText; i++)
                {
                    if (Main.combatText[i] != null && Main.combatText[i].active)
                    {
                        Main.combatText[i].active = false;
                    }
                }
            }

            if (_scanTickCounter % 10 == 0)
            {
                int currentDust = 0;
                for (int i = 0; i < Main.maxDust; i++)
                {
                    if (Main.dust[i] != null && Main.dust[i].active)
                        currentDust++;
                }

                int currentProjectiles = 0;
                for (int i = 0; i < Main.maxProjectiles; i++)
                {
                    if (Main.projectile[i] != null && Main.projectile[i].active)
                        currentProjectiles++;
                }

                bool isBossActive = false;
                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    if (Main.npc[i] != null && Main.npc[i].active && Main.npc[i].boss)
                    {
                        isBossActive = true;
                        break;
                    }
                }

                int newGoreCount = 0;
                int totalGoreCount = 0;
                for (int i = 0; i < Main.maxGore; i++)
                {
                    Gore g = Main.gore[i];
                    if (g != null && g.active)
                    {
                        if (g.timeLeft > 580)
                        {
                            newGoreCount++;
                            if (newGoreCount % 2 == 0)
                            {
                                g.active = false;
                                continue;
                            }
                            g.timeLeft = 180;
                        }

                        totalGoreCount++;
                        if (totalGoreCount > 15)
                        {
                            g.active = false;
                        }
                    }
                }

                bool heavyEffect = isBossActive || currentDust > 60 || currentProjectiles > 35;
                if (heavyEffect)
                {
                    _boostHoldTimer = 180;
                }
            }

            if (_boostHoldTimer > 0)
            {
                _boostHoldTimer--;
            }

            if (_dmgHideTimer > 0)
            {
                _dmgHideTimer--;
                if (_dmgHideTimer == 0)
                {
                    _prevTotalDmg = 0;
                    _lastHitDmg = 0;
                }
            }

            if (Main.instance != null)
            {
                bool unlockFps = _boostHoldTimer > 0;
                if (Main.instance.IsFixedTimeStep == unlockFps)
                {
                    Main.instance.IsFixedTimeStep = !unlockFps;
                }
            }

            if (Lighting.Mode != LightMode.Retro)
            {
                Lighting.Mode = LightMode.Retro;
            }

            if (Main.WaveQuality != 1)
            {
                Main.WaveQuality = 1;
            }

            Main.UseHeatDistortion = false;

            if (Liquid.skipCount < 2)
            {
                Liquid.skipCount = 2;
            }

            Main.windSpeedTarget = Math.Clamp(Main.windSpeedTarget, -0.12f, 0.12f);
            Main.windSpeedCurrent = Math.Clamp(Main.windSpeedCurrent, -0.12f, 0.12f);
            Main.maxRain = 0;

            if (Main.gamePaused && !_wasPaused)
            {
                GC.Collect(1, GCCollectionMode.Optimized, false);
            }
            _wasPaused = Main.gamePaused;
        }

        public override void PostDrawInterface(SpriteBatch spriteBatch)
        {
            if (Main.dedServ || Main.gameMenu)
                return;

            _frameCounter++;
            if (_fpsStopwatch.ElapsedMilliseconds >= 1000)
            {
                _currentFps = _frameCounter;
                _frameCounter = 0;
                _fpsStopwatch.Restart();
            }

            Color fpsColor;
            if (_currentFps < 30)
            {
                fpsColor = Color.Red;
            }
            else if (_currentFps <= 39)
            {
                fpsColor = Color.Yellow;
            }
            else if (_currentFps <= 60)
            {
                fpsColor = Color.LimeGreen;
            }
            else
            {
                fpsColor = Color.DeepSkyBlue;
            }

            bool isBoosted = _boostHoldTimer > 0;
            string modeText = isBoosted ? "UNLIMITED" : "60 CAP";
            string hudText = $"FPS: {_currentFps} [{modeText}]";

            Vector2 fpsPos = new Vector2(Main.screenWidth * 0.5f, 14f);
            Utils.DrawBorderString(spriteBatch, hudText, fpsPos, fpsColor, 0.85f, 0.5f, 0f);

            if (_dmgHideTimer > 0)
            {
                long totalDmg = _prevTotalDmg + _lastHitDmg;
                Color dmgColor;

                if (totalDmg < 100)
                {
                    dmgColor = Color.White;
                }
                else if (totalDmg < 1000)
                {
                    dmgColor = Color.Red;
                }
                else if (totalDmg < 2000)
                {
                    dmgColor = Color.Yellow;
                }
                else if (totalDmg < 5000)
                {
                    dmgColor = Color.LimeGreen;
                }
                else if (totalDmg < 10000)
                {
                    dmgColor = Color.DeepSkyBlue;
                }
                else if (totalDmg < 25000)
                {
                    dmgColor = Color.MediumOrchid;
                }
                else
                {
                    dmgColor = Main.DiscoColor;
                }

                string dmgText = _prevTotalDmg > 0
                    ? $"dmg {_prevTotalDmg}+{_lastHitDmg}"
                    : $"dmg {_lastHitDmg}";

                Vector2 dmgPos = new Vector2(Main.screenWidth * 0.5f, 36f);
                Utils.DrawBorderString(spriteBatch, dmgText, dmgPos, dmgColor, 0.8f, 0.5f, 0f);
            }
        }
    }
}
