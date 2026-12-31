using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace MisseisTaticos
{
    public class Building_MissileSilo : Building, IThingHolder
    {
        private ThingOwner<Thing> innerContainer;
        public bool autoLoad = true;
        public MissileKind wantedKind = MissileKind.None; // None = qualquer tipo

        // Animação do silo fechando após o lançamento
        private const int CloseFrames = 30;
        private const int TicksPerCloseFrame = 2;
        private int closeTicks = -1; // -1 = sem animação

        // Animação do silo abrindo quando um míssil é carregado
        private const int OpenFrames = 24;
        private const int TicksPerOpenFrame = 2;
        private int openTicks = -1; // -1 = sem animação

        // Contagem regressiva antes do lançamento
        private IntVec3 pendingTarget = IntVec3.Invalid;
        private int countdownTicks = -1; // -1 = sem contagem

        // Recarga do silo depois de um lançamento
        private int cooldownLeft = 0;

        private static string FormatTime(int ticks)
        {
            int total = Mathf.CeilToInt(ticks / 60f);
            return total >= 60 ? (string)"MT_TimeMinSec".Translate(total / 60, total % 60) : (string)"MT_TimeSec".Translate(total);
        }

        /// <summary>Durante a contagem regressiva o jogo não pode passar de velocidade normal (pausa continua permitida).</summary>
        private static void ForceNormalSpeed()
        {
            if (Find.TickManager != null && Find.TickManager.CurTimeSpeed > TimeSpeed.Normal)
            {
                Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
            }
        }

        private void PlaySound(SoundDef snd)
        {
            if (snd != null && Spawned) snd.PlayOneShot(new TargetInfo(Position, Map));
        }

        private static readonly Dictionary<string, Graphic> graphicCache = new Dictionary<string, Graphic>();

        public Building_MissileSilo()
        {
            innerContainer = new ThingOwner<Thing>(this, true, LookMode.Deep);
        }

        // ---------- Estado ----------

        public Thing Missile => innerContainer.Count > 0 ? innerContainer[0] : null;
        public bool Loaded => innerContainer.Count > 0;

        public MissileKind LoadedKind
        {
            get
            {
                Thing m = Missile;
                if (m == null) return MissileKind.None;
                MissileItemExtension ext = m.def.GetModExtension<MissileItemExtension>();
                return ext != null ? ext.kind : MissileKind.None;
            }
        }

        private SiloExtension Ext => def.GetModExtension<SiloExtension>() ?? new SiloExtension();

        public bool PowerOn
        {
            get
            {
                CompPowerTrader power = GetComp<CompPowerTrader>();
                return power == null || power.PowerOn;
            }
        }

        public bool AcceptsMissile(Thing t)
        {
            if (Loaded || t == null || cooldownLeft > 0) return false;
            MissileItemExtension ext = t.def.GetModExtension<MissileItemExtension>();
            if (ext == null || ext.projectile == null) return false;
            return wantedKind == MissileKind.None || wantedKind == ext.kind;
        }

        public static string KindLabel(MissileKind k)
        {
            switch (k)
            {
                case MissileKind.Toxic: return "MT_KindToxic".Translate();
                case MissileKind.Incendiary: return "MT_KindIncendiary".Translate();
                case MissileKind.Explosive: return "MT_KindExplosive".Translate();
                default: return "MT_KindAny".Translate();
            }
        }

        // ---------- Gráfico: muda conforme o míssil carregado ----------

        private int CloseFrameIndex
        {
            get { return Mathf.Clamp(closeTicks / TicksPerCloseFrame, 0, CloseFrames - 1); }
        }

        private int OpenFrameIndex
        {
            get { return Mathf.Clamp(openTicks / TicksPerOpenFrame, 0, OpenFrames - 1); }
        }

        public override Graphic Graphic
        {
            get
            {
                string suffix;
                MissileKind kind = LoadedKind;
                string kindName = kind == MissileKind.Toxic ? "Toxic"
                                : kind == MissileKind.Incendiary ? "Incendiary"
                                : kind == MissileKind.Explosive ? "Explosive" : null;
                if (kindName != null)
                {
                    // carregado: durante a abertura mostra os quadros de abertura; depois o sprite aberto
                    suffix = openTicks >= 0 ? "Open_" + kindName + "_" + OpenFrameIndex : kindName;
                }
                else
                {
                    suffix = closeTicks >= 0 ? "Close_" + CloseFrameIndex : "Closed";
                }
                string path = "Things/Building/MT_Silo_" + suffix;
                Graphic g;
                if (!graphicCache.TryGetValue(path, out g) || g == null)
                {
                    Vector2 size = def.graphicData != null ? def.graphicData.drawSize : new Vector2(4f, 4f);
                    g = GraphicDatabase.Get<Graphic_Single>(path, ShaderDatabase.Cutout, size, Color.white);
                    graphicCache[path] = g;
                }
                return g;
            }
        }

        protected override void Tick()
        {
            base.Tick();

            if (cooldownLeft > 0)
            {
                cooldownLeft--;
                if (cooldownLeft == 0 && Faction == Faction.OfPlayer)
                {
                    Messages.Message("MT_MsgSiloReady".Translate(), this, MessageTypeDefOf.TaskCompletion, false);
                }
            }

            if (countdownTicks >= 0)
            {
                if (!Loaded || !PowerOn)
                {
                    countdownTicks = -1; // abortado: sem míssil ou sem energia
                    Messages.Message("MT_MsgAborted".Translate(), this, MessageTypeDefOf.NegativeEvent, false);
                }
                else
                {
                    ForceNormalSpeed();
                    countdownTicks--;
                    if (countdownTicks <= 0)
                    {
                        countdownTicks = -1;
                        Launch(new LocalTargetInfo(pendingTarget));
                    }
                }
            }

            if (openTicks >= 0)
            {
                int before = OpenFrameIndex;
                openTicks++;
                if (openTicks >= OpenFrames * TicksPerOpenFrame)
                {
                    openTicks = -1; // termina: sprite do silo aberto com o míssil
                    RefreshGraphic();
                    PlaySound(Ext.couplingSound);
                }
                else if (OpenFrameIndex != before)
                {
                    RefreshGraphic();
                }
            }

            if (closeTicks >= 0)
            {
                int before = CloseFrameIndex;
                closeTicks++;
                if (closeTicks >= CloseFrames * TicksPerCloseFrame)
                {
                    closeTicks = -1; // termina: volta ao sprite "fechado"
                    RefreshGraphic();
                }
                else if (CloseFrameIndex != before)
                {
                    RefreshGraphic();
                }
            }
        }

        private void RefreshGraphic()
        {
            if (Spawned)
            {
                DirtyMapMesh(Map);
            }
        }

        // ---------- Carregar / descarregar ----------

        public void NotifyLoaded()
        {
            closeTicks = -1;
            openTicks = 0; // começa a animação das portas abrindo
            RefreshGraphic();
            PlaySound(Ext.openSound);
        }

        public bool TryLoad(Thing missile)
        {
            if (!AcceptsMissile(missile)) return false;
            bool ok = innerContainer.TryAdd(missile, true);
            if (ok) NotifyLoaded();
            return ok;
        }

        public void Unload()
        {
            if (!Loaded || !Spawned) return;
            innerContainer.TryDropAll(Position, Map, ThingPlaceMode.Near);
            autoLoad = false;
            openTicks = -1;
            closeTicks = 0; // fecha as portas com animação
            RefreshGraphic();
            PlaySound(Ext.closeSound);
        }

        // ---------- Lançamento ----------

        public bool InRange(IntVec3 cell)
        {
            float d = (cell - Position).LengthHorizontal;
            return d <= Ext.maxRange && d >= Ext.minRange;
        }

        public void Launch(LocalTargetInfo target)
        {
            if (!Loaded || !Spawned) return;
            if (!PowerOn)
            {
                Messages.Message("MT_MsgNoPower".Translate(), this, MessageTypeDefOf.RejectInput, false);
                return;
            }
            IntVec3 cell = target.Cell;
            if (!cell.InBounds(Map) || !InRange(cell))
            {
                Messages.Message("MT_MsgOutOfRange".Translate(), this, MessageTypeDefOf.RejectInput, false);
                return;
            }

            MissileItemExtension ext = Missile.def.GetModExtension<MissileItemExtension>();
            if (ext == null || ext.projectile == null) return;

            Projectile_Missile proj = GenSpawn.Spawn(ext.projectile, Position, Map) as Projectile_Missile;
            innerContainer.ClearAndDestroyContents(DestroyMode.Vanish);
            openTicks = -1;
            closeTicks = 0; // começa a animação das portas fechando
            cooldownLeft = Ext.cooldownTicks;
            RefreshGraphic();
            PlaySound(Ext.closeSound);
            if (proj == null)
            {
                Log.Error("[Tactical Missiles] The projectile is not a Projectile_Missile.");
                return;
            }

            proj.impactCell = cell;
            proj.originPos = DrawPos;
            proj.Launch(this, DrawPos, new LocalTargetInfo(cell), new LocalTargetInfo(cell), ProjectileHitFlags.IntendedTarget);

            // efeitos de lançamento
            for (int i = 0; i < 8; i++)
            {
                FleckMaker.ThrowSmoke(DrawPos + new Vector3(Rand.Range(-1f, 1f), 0f, Rand.Range(-1f, 1f)), Map, Rand.Range(1.2f, 2.2f));
            }
            PlaySound(Ext.launchSound);
        }

        /// <summary>Valida e inicia a contagem regressiva; o lançamento acontece quando ela termina.</summary>
        public void ScheduleLaunch(LocalTargetInfo target)
        {
            if (!Loaded || !Spawned || countdownTicks >= 0) return;
            if (!PowerOn)
            {
                Messages.Message("MT_MsgNoPower".Translate(), this, MessageTypeDefOf.RejectInput, false);
                return;
            }
            IntVec3 cell = target.Cell;
            if (!cell.InBounds(Map) || !InRange(cell))
            {
                Messages.Message("MT_MsgOutOfRange".Translate(), this, MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (Ext.launchDelayTicks <= 0)
            {
                Launch(target);
                return;
            }
            pendingTarget = cell;
            countdownTicks = Ext.launchDelayTicks;
            if (Find.TickManager.CurTimeSpeed > TimeSpeed.Normal)
            {
                Messages.Message("MT_MsgSpeedLocked".Translate(), this, MessageTypeDefOf.NeutralEvent, false);
            }
            ForceNormalSpeed();
            PlaySound(Ext.countdownSound);
        }

        private void BeginTargeting()
        {
            TargetingParameters parms = new TargetingParameters();
            parms.canTargetLocations = true;
            parms.validator = (TargetInfo t) => t.Cell.InBounds(Map) && InRange(t.Cell);
            Find.Targeter.BeginTargeting(parms, delegate (LocalTargetInfo t) { ScheduleLaunch(t); });
        }

        // ---------- Gizmos ----------

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos()) yield return g;
            if (Faction != Faction.OfPlayer) yield break;

            Command_Action launch = new Command_Action();
            launch.defaultLabel = "MT_LaunchLabel".Translate();
            launch.defaultDesc = "MT_LaunchDesc".Translate();
            launch.icon = IconFor(LoadedKind);
            launch.action = BeginTargeting;
            if (cooldownLeft > 0) launch.Disable("MT_DisabledRecharging".Translate(FormatTime(cooldownLeft)));
            else if (!Loaded) launch.Disable("MT_DisabledEmpty".Translate());
            else if (!PowerOn) launch.Disable("MT_DisabledNoPower".Translate());
            else if (countdownTicks >= 0) launch.Disable("MT_DisabledCountdown".Translate());
            yield return launch;

            Command_Action unload = new Command_Action();
            unload.defaultLabel = "MT_UnloadLabel".Translate();
            unload.defaultDesc = "MT_UnloadDesc".Translate();
            unload.icon = ContentFinder<Texture2D>.Get("UI/MT_Icon_Silo", true);
            unload.action = Unload;
            if (!Loaded) unload.Disable("MT_DisabledEmpty".Translate());
            else if (countdownTicks >= 0) unload.Disable("MT_DisabledCountdown".Translate());
            yield return unload;

            Command_Toggle auto = new Command_Toggle();
            auto.defaultLabel = "MT_AutoLabel".Translate();
            auto.defaultDesc = "MT_AutoDesc".Translate();
            auto.icon = ContentFinder<Texture2D>.Get("UI/MT_Icon_Silo", true);
            auto.isActive = () => autoLoad;
            auto.toggleAction = delegate { autoLoad = !autoLoad; };
            yield return auto;

            Command_Action pick = new Command_Action();
            pick.defaultLabel = "MT_TypeLabel".Translate(KindLabel(wantedKind));
            pick.defaultDesc = "MT_TypeDesc".Translate();
            pick.icon = IconFor(wantedKind);
            pick.action = delegate
            {
                wantedKind = (MissileKind)(((int)wantedKind + 1) % 4);
            };
            yield return pick;
        }

        private static Texture2D IconFor(MissileKind k)
        {
            switch (k)
            {
                case MissileKind.Toxic: return ContentFinder<Texture2D>.Get("UI/MT_Icon_Toxic", true);
                case MissileKind.Incendiary: return ContentFinder<Texture2D>.Get("UI/MT_Icon_Incendiary", true);
                case MissileKind.Explosive: return ContentFinder<Texture2D>.Get("UI/MT_Icon_Explosive", true);
                default: return ContentFinder<Texture2D>.Get("UI/MT_Icon_Silo", true);
            }
        }

        public override string GetInspectString()
        {
            string s = base.GetInspectString();
            string missileText = Loaded ? Missile.LabelCap.ToString() : "MT_InspEmpty".Translate().ToString();
            string extra = "MT_InspMissile".Translate(missileText).ToString() + "\n" + "MT_InspPreferred".Translate(KindLabel(wantedKind)).ToString();
            if (!autoLoad) extra += " " + "MT_InspAutoOff".Translate().ToString();
            if (cooldownLeft > 0) extra += "\n" + "MT_InspRecharging".Translate(FormatTime(cooldownLeft)).ToString();
            if (countdownTicks >= 0) extra += "\n" + "MT_InspLaunchIn".Translate(Mathf.CeilToInt(countdownTicks / 60f)).ToString();
            return string.IsNullOrEmpty(s) ? extra : s + "\n" + extra;
        }

        public override void DrawExtraSelectionOverlays()
        {
            base.DrawExtraSelectionOverlays();
            GenDraw.DrawRadiusRing(Position, Ext.maxRange);
        }

        // ---------- IThingHolder ----------

        public ThingOwner GetDirectlyHeldThings()
        {
            return innerContainer;
        }

        public void GetChildHolders(List<IThingHolder> outChildren)
        {
            ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());
        }

        // ---------- Ciclo de vida ----------

        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            if (Map != null && innerContainer.Count > 0)
            {
                innerContainer.TryDropAll(Position, Map, ThingPlaceMode.Near);
            }
            base.DeSpawn(mode);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Deep.Look(ref innerContainer, "innerContainer", this);
            Scribe_Values.Look(ref autoLoad, "autoLoad", true);
            Scribe_Values.Look(ref wantedKind, "wantedKind", MissileKind.None);
            Scribe_Values.Look(ref closeTicks, "closeTicks", -1);
            Scribe_Values.Look(ref openTicks, "openTicks", -1);
            Scribe_Values.Look(ref pendingTarget, "pendingTarget", IntVec3.Invalid);
            Scribe_Values.Look(ref countdownTicks, "countdownTicks", -1);
            Scribe_Values.Look(ref cooldownLeft, "cooldownLeft", 0);
        }
    }
}
