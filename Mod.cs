using MegaCrit.Sts2.Core.Entities.Ancients;using MegaCrit.Sts2.Core.Nodes.Vfx;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using STS2RitsuLib.Compat;

using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.DevConsole.ConsoleCommands;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models.PotionPools;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
namespace BugslayerLegacy;
public abstract class ShilaGift:CustomRelicModel {
 public override RelicRarity Rarity=>RelicRarity.Ancient;
 public override bool HasUponPickupEffect=>true;
 protected abstract string TitleZh{get;}
 protected abstract string Detail{get;}
 public override List<(string,string)> Localization=>new RelicLoc(TitleZh,Detail,"希拉留下的行囊。",Array.Empty<(string,string)>());
 protected async Task Give<T>(bool upgrade=false) where T:CardModel {
  var c=((RunState)Owner.RunState).CreateCard<T>(Owner);
  if(upgrade)CardCmd.Upgrade(c,CardPreviewStyle.EventLayout);
  await CardPileCmd.Add(c,PileType.Deck,CardPilePosition.Bottom,this,false);
 }
}
[Pool(typeof(EventRelicPool))]
public sealed class BugSpray:ShilaGift {
 protected override string TitleZh=>"杀虫剂";
 protected override string Detail=>"获得时，为牌组中所有可附魔的打击牌附加2层锋利。基础打击还会攻击所有敌人，并获得消耗。";
 protected override string IconBaseName=>"snecko_skull";
 public override Task AfterObtained(){
  foreach(var c in Owner.Deck.Cards.Where(x=>x.Tags.Contains(CardTag.Strike)&&x.Enchantment==null&&ModelDb.Enchantment<SprayCoating>().CanEnchant(x)).ToArray())
    if(c.Rarity==CardRarity.Basic)CardCmd.Enchant<SprayCoating>(c,2);else if(ModelDb.Enchantment<Sharp>().CanEnchant(c))CardCmd.Enchant<Sharp>(c,2);
  return Task.CompletedTask;
 }
}
public sealed class SprayCoating:CustomEnchantmentModel,ILocalizationProvider {
 public string LocTable=>"enchantments";
 public List<(string,string)> Localization=>new(){("title","杀虫剂"),("description","锋利 2。攻击所有敌人。消耗。")};
 protected override string CustomIconPath=>ModelDb.Enchantment<Sharp>().IconPath;
 public override bool CanEnchantCardType(CardType t)=>t==CardType.Attack;
 public override decimal EnchantDamageAdditive(decimal damage,ValueProp props)=>props.IsPoweredAttack()?Amount:0m;
 protected override void OnEnchant()=>Card.AddKeyword(CardKeyword.Exhaust);
}
[HarmonyPatch(typeof(AttackCommand),nameof(AttackCommand.Targeting),new Type[]{typeof(Creature)})]
static class SprayTargets {
 static bool Prefix(AttackCommand __instance,ref AttackCommand __result){
  if(__instance.ModelSource is not CardModel card||card.Enchantment is not SprayCoating||card.CombatState==null)return true;
  __result=__instance.TargetingAllOpponents(card.CombatState);return false;
 }
}
[Pool(typeof(EventRelicPool))]
public sealed class SignalDevice:ShilaGift {
 protected override string TitleZh=>"呼救装置";
 protected override string Detail=>"将2张带有消耗的先古牌「呼救」加入牌组。每张花费3点能量，召来25点生命的希拉。再次呼救时她回满生命并再次出击。";
 protected override string IconBaseName=>"anchor";
 public override Task AfterCombatEnd(CombatRoom room)=>ShilaStage.Depart(Owner);
 public override async Task AfterObtained(){await Give<CallShila>();await Give<CallShila>();}
}
[HarmonyPatch(typeof(MegaCrit.Sts2.Core.Nodes.Cards.NCard),"UpdatePortrait")]
static class RescueFoil {
 static Godot.ShaderMaterial light;
 static Godot.ShaderMaterial Light(){
  if(light!=null&&Godot.GodotObject.IsInstanceValid(light))return light;
  var shader=new Godot.Shader { Code=@"shader_type canvas_item;
varying vec4 tint;
void vertex(){tint=COLOR;}
void fragment(){
 vec2 p=UV;
 float y=p.y*1.40-0.40*smoothstep(0.0,1.0,max(0.0,p.y-0.48)/0.52);
 vec2 q=vec2((p.x-0.5)*0.75+0.5,y);
 vec4 base=texture(TEXTURE,q);
 float gold=smoothstep(0.09,0.35,base.r-base.b)*smoothstep(0.48,0.9,base.r);
 float wave=fract(TIME*0.20)*1.95-0.45;
 float sweep=1.0-smoothstep(0.0,0.115,abs(p.y+0.32*(p.x-0.5)-wave));
 float halo=max(0.0,1.0-length((p-vec2(0.56,0.03))*vec2(2.7,3.6)));
 float edge=smoothstep(0.26,0.48,abs(p.x-0.5));
 float glint=gold*(0.045+0.38*sweep)+halo*(0.09+0.055*sin(TIME*2.1))+edge*gold*(0.07+0.07*sin(TIME*3.0-p.y*20.0));
 vec3 rgb=base.rgb+vec3(1.0,0.68,0.23)*glint;

 rgb=mix(rgb,vec3(0.045,0.038,0.065),smoothstep(0.51,0.86,p.y)*0.59);
 vec2 delta=abs((p-vec2(0.5))*vec2(1.0,1.42))-vec2(0.438,0.648);
 float inset=0.062-length(max(delta,vec2(0.0)))-min(max(delta.x,delta.y),0.0);
 float d=abs(inset-0.006);
 float rim=(0.33*exp(-d*155.0)+0.16*exp(-d*34.0))*(0.92+0.08*sin(TIME*1.8));
 rgb+=vec3(0.31,1.0,0.58)*rim;
 COLOR=vec4(rgb,base.a)*tint;
}" };
  return light=new Godot.ShaderMaterial{Shader=shader};
 }
 static void Postfix(MegaCrit.Sts2.Core.Nodes.Cards.NCard __instance,Godot.TextureRect ____ancientPortrait,Godot.TextureRect ____ancientBorder,Godot.TextureRect ____ancientBorderGlassOverlay,Godot.TextureRect ____ancientTextBg){
  var art=____ancientPortrait;
  if(art==null)return;
  if(__instance.Model is CallShila){
   if(!art.HasMeta("shila_active")){
    if(art.Material!=null)art.SetMeta("shila_prev",art.Material);
    art.SetMeta("shila_active",true);
   }
   var bg=____ancientTextBg;
   if(bg!=null){
    if(!bg.HasMeta("shila_bg"))bg.SetMeta("shila_bg",bg.SelfModulate);
    var color=bg.GetMeta("shila_bg").AsColor();
    color.A*=0.67f;
    bg.SelfModulate=color;
   }
   art.Material=Light();
   if(____ancientBorder!=null)____ancientBorder.Visible=false; if(____ancientBorderGlassOverlay!=null)____ancientBorderGlassOverlay.Visible=false;
  }else if(art.HasMeta("shila_active")){
   art.Material=art.HasMeta("shila_prev")?art.GetMeta("shila_prev").AsGodotObject() as Godot.Material:null;
   if(____ancientTextBg!=null&&____ancientTextBg.HasMeta("shila_bg")){
    ____ancientTextBg.SelfModulate=____ancientTextBg.GetMeta("shila_bg").AsColor();
    ____ancientTextBg.RemoveMeta("shila_bg");
   }
   art.RemoveMeta("shila_active");
   if(art.HasMeta("shila_prev"))art.RemoveMeta("shila_prev");
   if(____ancientBorder!=null)____ancientBorder.Visible=__instance.Model?.Rarity==CardRarity.Ancient; if(____ancientBorderGlassOverlay!=null)____ancientBorderGlassOverlay.Visible=__instance.Model?.Rarity==CardRarity.Ancient;
  }
 }
}
[Pool(typeof(EventCardPool))]
public sealed class CallShila:CustomCardModel {
 public CallShila():base(3,CardType.Skill,CardRarity.Ancient,TargetType.Self){}
 public override IEnumerable<CardKeyword> CanonicalKeywords=>new[]{CardKeyword.Exhaust};
 static Godot.Texture2D sky;
 public override Godot.Texture2D CustomPortrait {
  get {
   if(sky==null){
    using var img=new Godot.Image();
    if(img.LoadPngFromBuffer(File.ReadAllBytes(Entry.FileAt("call.png")))!=Godot.Error.Ok)return Art.Get("icons",13,320);
    sky=Godot.ImageTexture.CreateFromImage(img);
   }
   return sky;
  }
 }
 public override List<(string,string)> Localization=>new CardLoc("呼救","召唤25点生命的希拉，替你承受未格挡伤害。若已在场，回满她的生命。随后希拉使用一次压扁或消杀。",Array.Empty<(string,string)>());
 protected override void OnUpgrade()=>EnergyCost.UpgradeBy(-1);
 protected override async Task OnPlay(PlayerChoiceContext ctx,CardPlay play){
  var pet=ShilaPet.Find(Owner);
  if(pet==null){
   pet=await PlayerCmd.AddPet<ShilaPet>(Owner);
   if(pet==null||!pet.IsAlive)return;
   Godot.GD.Print("[BugslayerLegacy] Shila arrived hp="+pet.CurrentHp+" osty="+Owner.IsOstyAlive);
   await ShilaStage.Enter(pet);
  }else{
   int missing=Math.Max(0,pet.MaxHp-pet.CurrentHp);
   if(missing>0)await CreatureCmd.Heal(pet,missing,true);
   Godot.GD.Print("[BugslayerLegacy] Shila recalled hp="+pet.CurrentHp);
  }
  if(!pet.IsAlive||pet.CombatState==null||!CombatManager.Instance.IsInProgress)return;
  await ShilaStage.Strike(pet);
  await ShilaPet.CallAttack(ctx,pet);
 }
}
public sealed class ShilaPet:CustomMonsterModel,ILocalizationProvider {
 public string LocTable=>"monsters";
 public List<(string,string)> Localization=>new(){("name","希拉"),("moves.WATCH.title","掩护")};
 public override int MinInitialHp=>25;
 public override int MaxInitialHp=>25;
 public override bool HasDeathSfx=>false;
 public override bool IsHealthBarVisible=>true;
 public override float DeathAnimLengthOverride=>.53f;
 protected override MonsterMoveStateMachine GenerateMoveStateMachine(){
  var watch=new MoveState("WATCH",_=>Task.CompletedTask,Array.Empty<MegaCrit.Sts2.Core.MonsterMoves.Intents.AbstractIntent>());
  watch.FollowUpState=watch;
  return new MonsterMoveStateMachine(new[]{watch},watch);
 }
 public override NCreatureVisuals CreateCustomVisuals()=>ShilaStage.Build();
 internal static Creature Find(Player p)=>p?.PlayerCombatState?.Pets.FirstOrDefault(c=>c.Monster is ShilaPet&&c.IsAlive);
 internal static async Task CallAttack(PlayerChoiceContext ctx,Creature pet){
  var state=pet.CombatState;
  if(!pet.IsAlive||state==null)return;
  var foes=state.HittableEnemies.ToArray();
  Godot.GD.Print("[BugslayerLegacy] Shila call attack enemies="+foes.Length);
  if(foes.Length==1){
   await CreatureCmd.Damage(ctx,foes[0],10,ValueProp.Unpowered,pet);
   if(foes[0].IsAlive&&pet.IsAlive)await PowerCmd.Apply<VulnerablePower>(ctx,foes[0],2,pet,null,false);
  }else if(foes.Length>1){
   for(int n=0;n<4&&pet.IsAlive&&CombatManager.Instance.IsInProgress;n++){
    var active=state.HittableEnemies.ToArray();if(active.Length==0)break;
    await CreatureCmd.Damage(ctx,active,3,ValueProp.Unpowered,pet);
   }
  }
 }
}
// Let the normal pipeline settle block, other protectors and overflow.
[HarmonyPatch(typeof(MegaCrit.Sts2.Core.Hooks.Hook),"ModifyUnblockedDamageTarget")]
static class ShilaCover {
 [HarmonyPriority(Priority.Last)]
 static void Postfix(Creature __1,decimal __2,ValueProp __3,ref Creature __result){
  if(__result!=__1||__1?.IsPlayer!=true||__2<=0||__3.HasFlag(ValueProp.Unblockable))return;
  var pet=ShilaPet.Find(__1.Player);
  if(pet!=null&&pet.CombatState==__1.CombatState)__result=pet;
 }
}
[HarmonyPatch(typeof(MonsterModel),nameof(MonsterModel.CreateVisuals))]
static class ShilaVisuals {
 [HarmonyPriority(Priority.First)]
 static bool Prefix(MonsterModel __instance,ref NCreatureVisuals __result){
  if(__instance is not ShilaPet)return true;
  __result=ShilaStage.Build();return false;
 }
}
[HarmonyPatch(typeof(NCreature),"StartDeathAnim")]
static class ShilaLeaves {
 static void Prefix(NCreature __instance){
  if(__instance.Entity?.Monster is ShilaPet)ShilaStage.Leave(__instance);
 }
}
[HarmonyPatch(typeof(NCreature),nameof(NCreature.ToggleIsInteractable))]
static class ShilaPetDisplay {
 static void Postfix(NCreature __instance,bool __0){
  // Adding another companion re-hides the entire display of ordinary pets.
  if(!__0&&__instance.Entity?.Monster is ShilaPet&&__instance.Entity.IsAlive)
   ShilaStage.RestoreMeter(__instance);
 }
}
static class ShilaStage {
 const float BattleScale=1.5f, ShiftRight=52f, ShiftUp=24f;
 static Godot.Texture2D sheet;
 static readonly (int x,int y)[] anchors={(212,333),(202,407),(207,404),(191,388),(167,388),(202,387),(192,398),(200,398),(208,399)};
 static void Pose(Godot.Sprite2D body,int i){
  if(!Godot.GodotObject.IsInstanceValid(body))return;
  int w=body.Texture.GetWidth()/3,h=body.Texture.GetHeight()/3;
  int left=i%3==2?14:0,right=i%3==1?14:0;
  body.RegionRect=new Godot.Rect2(i%3*w+left,i/3*h,w-left+right,h);
  body.Offset=new Godot.Vector2(left-anchors[i].x*w/418f,-anchors[i].y*h/418f);
 }
 public static NCreatureVisuals Build(){
  if(sheet==null){
   using var img=new Godot.Image();
   if(img.LoadPngFromBuffer(File.ReadAllBytes(Entry.FileAt("shila.png")))!=Godot.Error.Ok)throw new InvalidDataException("shila.png");
   sheet=Godot.ImageTexture.CreateFromImage(img);
  }
  var root=new NCreatureVisuals{Name="ShilaVisuals"};
  void Part(string name,Godot.Node n){n.Name=name;root.AddChild(n);n.Owner=root;n.UniqueNameInOwner=true;}
  var sprite=new Godot.Sprite2D{Texture=sheet,Centered=false,RegionEnabled=true,RegionFilterClipEnabled=true,Scale=Godot.Vector2.One*(252f*BattleScale/(sheet.GetHeight()/3))};
  Pose(sprite,0);sprite.Modulate=Godot.Colors.Transparent;
  Part("Visuals",sprite);
  Part("Bounds",new Godot.Control{Position=new Godot.Vector2(-76*BattleScale,-241*BattleScale),Size=new Godot.Vector2(152*BattleScale,241*BattleScale),MouseFilter=Godot.Control.MouseFilterEnum.Ignore});
  Part("IntentPos",new Godot.Marker2D{Position=new Godot.Vector2(0,-278*BattleScale)});
  Part("CenterPos",new Godot.Marker2D{Position=new Godot.Vector2(0,-122*BattleScale)});
  Part("TalkPos",new Godot.Marker2D{Position=new Godot.Vector2(36*BattleScale,-220*BattleScale)});
  Part("FormVfx",new Godot.Control{MouseFilter=Godot.Control.MouseFilterEnum.Ignore});
  return root;
 }
 static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Godot.Sprite2D,Motion> motion=new();
 sealed class Motion {public Godot.Tween Tween;public bool Gone;public NCreatureStateDisplay HP;public bool Landed;}
 static Godot.Sprite2D Body(NCreature n)=>n?.Visuals?.GetNodeOrNull<Godot.Sprite2D>("Visuals");
 static NCreature Node(Creature c)=>NCombatRoom.Instance?.GetCreatureNode(c);
 static Godot.Tween Start(Godot.Sprite2D s,bool exit=false){
  if(!Godot.GodotObject.IsInstanceValid(s)||!s.IsInsideTree())return null;
  var m=motion.GetValue(s,_=>new Motion());
  if(m.Gone)return null;
  m.Gone=exit;
  if(exit&&Godot.GodotObject.IsInstanceValid(m.HP))m.HP.Hide();
  if(m.Tween!=null&&m.Tween.IsValid())m.Tween.Kill();
  s.Modulate=Godot.Colors.White;
  return m.Tween=s.CreateTween();
 }
 static void Frame(Godot.Tween t,Godot.Sprite2D s,int i)=>t.TweenCallback(Godot.Callable.From(()=>Pose(s,i)));
 static void Move(Godot.Tween t,Godot.Sprite2D s,float x,float y,double time)=>t.TweenProperty(s,"position",new Godot.Vector2(x,y),time).SetTrans(Godot.Tween.TransitionType.Quad).SetEase(Godot.Tween.EaseType.Out);
 internal static bool ShowMeter(bool landed,bool gone,bool alive,bool debugHidden)=>landed&&!gone&&alive&&!debugHidden;
 internal static void RestoreMeter(NCreature node){
  var s=Body(node);
  if(!Godot.GodotObject.IsInstanceValid(s)||!motion.TryGetValue(s,out var m)||!Godot.GodotObject.IsInstanceValid(m.HP))return;
  m.HP.Visible=ShowMeter(m.Landed,m.Gone,node.Entity.IsAlive,NCombatUi.IsDebugHidingHpBar);
 }
 static void Health(NCreature node,Creature pet,Godot.Sprite2D s){
  // NCreature owns %HealthBar (NCreatureStateDisplay), which in turn owns %HealthBar (NHealthBar).
  var display=node.GetNodeOrNull<NCreatureStateDisplay>("%HealthBar")??node.FindChildren("*","",true,false).OfType<NCreatureStateDisplay>().FirstOrDefault();
  if(display==null){Godot.GD.Print("[BugslayerLegacy] missing Shila state display");return;}
  motion.GetValue(s,_=>new Motion()).HP=display;
  display.Hide();
  var native=display.GetNodeOrNull<NHealthBar>("%HealthBar")??display.FindChildren("*","",true,false).OfType<NHealthBar>().FirstOrDefault();
  if(native==null)return;
  native.Show();
  void Refresh(int before,int after){
   if(Godot.GodotObject.IsInstanceValid(native)&&native.IsInsideTree())native.RefreshValues();
  }
  pet.CurrentHpChanged+=Refresh;pet.MaxHpChanged+=Refresh;
  native.TreeExiting+=()=>{pet.CurrentHpChanged-=Refresh;pet.MaxHpChanged-=Refresh;};
 }
 static void Land(Creature pet,NCreature node,Motion m){
  if(m.Gone||!pet.IsAlive)return;
  m.Landed=true;
  if(Godot.GodotObject.IsInstanceValid(m.HP)){
   RestoreMeter(node);
   m.HP.SetCreatureBounds(node.Hitbox);
   Godot.GD.Print($"[BugslayerLegacy] Shila native bar visible={m.HP.IsVisibleInTree()} hp={pet.CurrentHp}/{pet.MaxHp}");
  }
  try{
   var layer=NCombatRoom.Instance?.CombatVfxContainer;
   if(layer==null||!node.IsInsideTree())return;
   var puff=NSmokePuffVfx.Create(pet,NSmokePuffVfx.SmokePuffColor.Purple);
   if(puff==null)return;
   puff.Position=layer.GetGlobalTransform().AffineInverse()*(node.GlobalPosition+new Godot.Vector2(0,-9));
   puff.Scale=new Godot.Vector2(1.2f,.46f);
   layer.AddChild(puff);
  }catch(Exception ex){Godot.GD.Print("[BugslayerLegacy] landing vfx "+ex.Message);}
 }

 public static async Task Enter(Creature pet){
  var node=Node(pet);var s=Body(node);var t=Start(s);if(t==null)return;
  var owner=Node(pet.PetOwner.Creature);
  if(owner!=null){
   var front=owner.Position.X+164f;
   if(pet.PetOwner.IsOstyAlive&&Node(pet.PetOwner.Osty) is NCreature osty)
    front=Math.Max(front,osty.Position.X+145);
   node.Position=new Godot.Vector2(front+ShiftRight,owner.Position.Y+12-ShiftUp);
   node.ZIndex=1;
  }
  int hp=pet.CurrentHp;
  void Hit(int a,int b){
   int now=pet.CurrentHp;
   if(now<hp&&now>0)Hurt(s);
   hp=now;
  }
  pet.CurrentHpChanged+=Hit;
  s.TreeExiting+=()=>pet.CurrentHpChanged-=Hit;
  Health(node,pet,s);
  var meter=motion.GetValue(s,_=>new Motion());
  Pose(s,0);s.Position=new Godot.Vector2(-82,-Math.Max(950f,node.GlobalPosition.Y+280f));
  t.TweenProperty(s,"position",Godot.Vector2.Zero,.42).SetTrans(Godot.Tween.TransitionType.Quad).SetEase(Godot.Tween.EaseType.In);
  Frame(t,s,1);t.TweenCallback(Godot.Callable.From(()=>Land(pet,node,meter)));
  t.TweenInterval(.13);Frame(t,s,2);
  var timer=s.GetTree().CreateTimer(.56);
  await timer.ToSignal(timer,Godot.SceneTreeTimer.SignalName.Timeout);
 }
 public static async Task Strike(Creature pet){
  var s=Body(Node(pet));var t=Start(s);if(t==null)return;
  Pose(s,3);Move(t,s,-22,0,.14);Frame(t,s,4);Move(t,s,110,-5,.09);t.TweenInterval(.09);
  Frame(t,s,5);Move(t,s,66,0,.12);Frame(t,s,3);Move(t,s,0,0,.17);Frame(t,s,2);
  await Cmd.Wait(.23f,true);
 }
 static void Hurt(Godot.Sprite2D s){
  var t=Start(s);if(t==null)return;
  Pose(s,6);s.Modulate=new Godot.Color("ff9677");Move(t,s,-12,0,.045);
  Frame(t,s,7);Move(t,s,-32,-6,.08);t.Parallel().TweenProperty(s,"modulate",Godot.Colors.White,.11);
  Frame(t,s,6);Move(t,s,0,0,.14);Frame(t,s,2);
 }
 static bool Retreat(NCreature node,bool wounded){
  var s=Body(node);var t=Start(s,true);if(t==null)return false;
  Pose(s,wounded?7:1);Move(t,s,-14,0,.08);
  Frame(t,s,0);
  t.TweenProperty(s,"position",new Godot.Vector2(-Math.Max(720f,node.GlobalPosition.X+350f),-25),.39).SetTrans(Godot.Tween.TransitionType.Quad).SetEase(Godot.Tween.EaseType.In);
  t.Parallel().TweenProperty(s,"modulate",Godot.Colors.Transparent,.15).SetDelay(.24);
  t.TweenCallback(Godot.Callable.From(()=>node.Hide()));
  return true;
 }
 public static void Leave(NCreature node)=>Retreat(node,true);
 public static async Task Depart(Player p){
  var pet=ShilaPet.Find(p);if(pet==null)return;
  var node=Node(pet);if(node==null||!Retreat(node,false))return;
  var timer=node.GetTree().CreateTimer(.50);
  await timer.ToSignal(timer,Godot.SceneTreeTimer.SignalName.Timeout);
 }
}

[Pool(typeof(EventRelicPool))]
public sealed class MeatBook:ShilaGift {
 protected override string TitleZh=>"虫肉处理指南";
 protected override string Detail=>"获得10点生命上限。虫战胜利后，普通战恢复10点生命，强敌战获得5点生命上限，精英战获得8点生命上限。";
 protected override string IconBaseName=>"meat_on_the_bone";
 public override Task AfterObtained()=>CreatureCmd.GainMaxHp(Owner.Creature,10);
 bool bug;
 public override Task BeforeCombatStart(){bug=Owner.Creature.CombatState.Enemies.Any(c=>Hunt.IsBug(c.Monster?.GetType().Name));return Task.CompletedTask;}
 public override async Task AfterCombatVictory(CombatRoom room){
  if(!bug||room.RoomType is not (RoomType.Elite or RoomType.Monster))return;
  bug=false;Flash();
  if(room.RoomType==RoomType.Elite)await CreatureCmd.GainMaxHp(Owner.Creature,8);
  else if(!room.Encounter.IsWeak)await CreatureCmd.GainMaxHp(Owner.Creature,5);
  else await CreatureCmd.Heal(Owner.Creature,10,true);
 }
}
[Pool(typeof(EventRelicPool))]
public sealed class GearCare:ShilaGift {
 protected override string TitleZh=>"武器处理";
 protected override string Detail=>"获得升级后的压扁和消杀。选择牌组中的3张攻击牌，各附加2层锋利。";
 protected override string IconBaseName=>"whetstone";
 public override async Task AfterObtained(){
  await Give<Squash>(true);await Give<Exterminate>(true);
  var pool=Owner.Deck.Cards.Where(c=>c.Type==CardType.Attack&&c.Enchantment==null&&ModelDb.Enchantment<Sharp>().CanEnchant(c)).ToList();
  int n=Math.Min(3,pool.Count);
  if(n>0){
   var picks=await CardSelectCmd.FromDeckForEnchantment(pool,ModelDb.Enchantment<Sharp>(),2,new CardSelectorPrefs(CardSelectorPrefs.EnchantSelectionPrompt,n));
   foreach(var card in picks.ToList())CardCmd.Enchant<Sharp>(card,2);
  }
 }
}

[ModInitializer(nameof(Init))]
public static class Entry {
 public static string FileAt(string name)=>Path.Combine(Path.GetDirectoryName(typeof(Entry).Assembly.Location),name);
 public static void Init(){
  new Harmony("bugslayer.legacy").PatchAll(typeof(Entry).Assembly);
  Godot.GD.Print("[BugslayerLegacy] 0.10.2 BaseLib="+RitsuModManager.IsModLoaded("BaseLib",null));
 }
}
[HarmonyPatch(typeof(RunManager),nameof(RunManager.GenerateRooms))]
static class Selection {
 // Independent roll. Do not add to BaseLib's uniform draw as well.
 public static bool Pick(ulong seed)=>new MegaCrit.Sts2.Core.Random.Rng(seed,"BugslayerLegacy.Hive.v1").NextInt(4)<3;
 static RoomSet Rooms(ActModel act)=>(RoomSet)AccessTools.Field(typeof(ActModel),"_rooms").GetValue(act);
 public static bool Apply(ActModel act,ulong seed,Func<AncientEventModel> expert){
  if(act is not Hive || !Pick(seed))return false;
  var rooms=Rooms(act);
  if(rooms==null || !rooms.HasAncient || rooms.Ancient is BugslayerExpert)return false;
  
  rooms.Ancient=expert();
  return true;
 }
 // Only an actual first-act claim consumes the Hive opening.
 public static bool Paid(RunState run){
  if(run==null||run.Players.Count!=1)return false;
  var history=run.MapPointHistory;
  if(Claimed(history))return true; if(RelicLab.Installed)return false;
  int end=history!=null&&history.Count>0?history[0].Count:0;
  return run.Players[0].Relics.Any(r=>(r is SwarmCore or DeepClean or HuntersLegacy or ShilaGift)&&(run.CurrentActIndex==0||r.FloorAddedToDeck<=end));
 }
 public static bool Claimed(IReadOnlyList<IReadOnlyList<MegaCrit.Sts2.Core.Runs.History.MapPointHistoryEntry>> history){
  return history!=null&&history.Count>0&&history[0].Any(p=>p.Rooms?.Any(r=>r.ModelId?.Entry=="BUGSLAYERLEGACY-BUGSLAYER_EXPERT")==true&&p.PlayerStats?.Any(s=>s.AncientChoices?.Any(c=>c.WasChosen)==true)==true);
 }
 public static void Reserve(RunState state){
  if(state.Acts.Count<2||state.Acts[1] is not Hive hive)return;
  var rooms=Rooms(hive);
  if(rooms!=null)rooms.Ancient=ModelDb.AncientEvent<BugslayerExpert>();
 }
 static void Postfix(RunManager __instance){
  var state=__instance.DebugOnlyGetState();
  if(state!=null)foreach(var act in state.Acts)OrdinaryEventFilter.Prune(act,state,Rooms(act));
  if(state!=null && state.Acts.Count>=2 && Apply(state.Acts[1],state.Rng.Seed,()=>ModelDb.AncientEvent<BugslayerExpert>()))
   Godot.GD.Print("[BugslayerLegacy] Hive ancient selected");
 }
}
[HarmonyPatch(typeof(RunManager),"EnterAct")]
static class HiveArrival {
 static void Prefix(RunManager __instance,int __0,out bool __state){
  __state=false;
  var run=__instance.DebugOnlyGetState();
  if(__0!=1||run==null||run.Acts.Count<2||run.Acts[1] is not Hive)return;
  __state=Selection.Paid(run);
  if(__state||Selection.Pick(run.Rng.Seed))Selection.Reserve(run);
 }
 static void Postfix(RunManager __instance,bool __state,ref Task __result){
  if(__state)__result=Continue(__instance,__result);
 }
 static async Task Continue(RunManager manager,Task entering){
  await entering;
  var run=manager.DebugOnlyGetState();
  if(run?.CurrentActIndex==1&&run.CurrentRoom is EventRoom room&&room.IsPreFinished&&room.CanonicalEvent is BugslayerExpert){
   var map=NMapScreen.Instance;
   if(map!=null){map.SetTravelEnabled(true);if(!map.IsOpen)map.Open(false);}
  }
 }
}
[HarmonyPatch(typeof(RunManager),"CreateRoom")]
static class HiveGate {
 [HarmonyPriority(Priority.Last)]
 static void Postfix(RunManager __instance,MapPointType __1,AbstractModel __2,ref AbstractRoom __result){
  if(__1!=MapPointType.Ancient||__result is not EventRoom)return;
  var run=__instance.DebugOnlyGetState();
  if(run?.CurrentActIndex!=1||run.Act is not Hive)return;
  bool paid=Selection.Paid(run);
  if(!paid&&!Selection.Pick(run.Rng.Seed))return;
  Selection.Reserve(run);
  var room=(EventRoom)__result;
  if(room.CanonicalEvent is not BugslayerExpert)room=new EventRoom(ModelDb.AncientEvent<BugslayerExpert>());
  if(paid)room.MarkPreFinished();
  __result=room;
  Godot.GD.Print("[BugslayerLegacy] Hive gate: "+(paid?"reward already taken, proceed":"offer expert"));
 }
}


// The base game has its own BUGSLAYER event, separate from the mod's Ancient.
// Filter only the ordinary draw queue. Do not touch PullAncient or other mods' ids.
[HarmonyPatch(typeof(ActModel),"PullNextEvent")]
static class OrdinaryEventFilter {
 internal static bool Excluded(EventModel e){
  if(e==null)return false;
  if(e is BugslayerExpert || e is MegaCrit.Sts2.Core.Models.Events.Bugslayer)return true;
  var key=e.Id?.Entry;
  if(string.Equals(key,"BUGSLAYER",StringComparison.OrdinalIgnoreCase))return true;
  return e.GetType().Assembly==typeof(EventModel).Assembly &&
         string.Equals(e.GetType().Name,"BugSlayer",StringComparison.OrdinalIgnoreCase);
 }
 [HarmonyPriority(Priority.First)]
 static void Prefix(ActModel __instance,RunState __0,RoomSet ____rooms)=>Prune(__instance,__0,____rooms);
 public static void Prune(ActModel __instance,RunState __0,RoomSet ____rooms){
  if(____rooms?.events==null)return;
  var queue=____rooms.events;
  int n=queue.Count;
  if(n==0||!queue.Any(Excluded))return;
  int consumed=Math.Max(0,____rooms.eventsVisited);
  int offset=consumed%n;
  int skipBefore=queue.Take(offset).Count(Excluded);
  int left=queue.Count(e=>!Excluded(e));
  if(left==0){
   // An exhausted or modded pool must never become empty.
   var pool=AccessTools.Property(typeof(ActModel),"AllEvents")?.GetValue(__instance) as IEnumerable<EventModel>;
   var next=pool?.FirstOrDefault(e=>e!=null&&e is not AncientEventModel&&!Excluded(e)&&e.IsAllowed(__0));
   if(next==null){Godot.GD.PushWarning("[BugslayerLegacy] no safe ordinary event in this custom pool");return;}
   queue.Clear();queue.Add(next);____rooms.eventsVisited=0;return;
  }
  queue.RemoveAll(Excluded);
  ____rooms.eventsVisited=consumed/n*left+offset-skipBefore;

 }
}
public sealed class BugslayerExpert:CustomAncientModel {
 bool probing;
 public override bool HealFromZero=>!probing&&base.HealFromZero;
 internal static async Task Probe(Player player){
  if(!RelicLab.Installed||!RelicLab.Busy||TestGuard.Solo()?.Players[0]!=player)return;
  var copy=(BugslayerExpert)ModelDb.AncientEvent<BugslayerExpert>().ToMutable();
  AccessTools.PropertySetter(typeof(EventModel),"Owner").Invoke(copy,new object[]{player});
  copy.probing=true;
  await copy.BeforeEventStarted(false);
 }
 protected override async Task BeforeEventStarted(bool isPreFinished){
  int hp=Owner.Creature.CurrentHp;
  await base.BeforeEventStarted(isPreFinished);
  Godot.GD.Print($"[BugslayerLegacy] heal probe={probing} prefinished={isPreFinished} before={hp} after={Owner.Creature.CurrentHp} max={Owner.Creature.MaxHp}");
 }
 protected override IReadOnlyList<EventOption> GenerateInitialOptions(){
  var result=base.GenerateInitialOptions();
  Godot.GD.Print("[BugslayerLegacy] rolled="+string.Join(", ",result.Select(o=>o.Relic?.Id?.Entry??o.TextKey)));
  return result;
 }
 public override bool IsValidForAct(ActModel act)=>false;
 public override bool ShouldForceSpawn(ActModel act,AncientEventModel original)=>false;
 protected override OptionPools MakeOptionPools=>new OptionPools(
  MakePool(AncientOption<SwarmCore>(1),AncientOption<DeepClean>(1)),
  MakePool(AncientOption<BugSpray>(1),AncientOption<SignalDevice>(1)),
  MakePool(AncientOption<MeatBook>(1),AncientOption<HuntersLegacy>(1),AncientOption<GearCare>(1)));
 public override string CustomMapIconPath=>"res://images/packed/map/ancients/ancient_node_tanx.png";
 public override string CustomMapIconOutlinePath=>"res://images/packed/map/ancients/ancient_node_tanx_outline.png";
 public override string CustomRunHistoryIconPath=>"res://images/ui/run_history/tanx.png";
 public override string CustomRunHistoryIconOutlinePath=>"res://images/ui/run_history/tanx_outline.png";
 public override IEnumerable<string> GetAssetPaths(IRunState run){
  yield return "res://scenes/events/ancient_event_layout.tscn";
  yield return "res://scenes/ui/ancient_name_banner.tscn";
 }
 internal const string Person="希拉";
 internal const string Intro="这翅膀，漂亮吧？它的主人可没这么讨人喜欢。\n挑件趁手的吧。别让它们靠得太近。";
 protected override AncientDialogueSet DefineDialogues(){
  var byHero=new Dictionary<string,IReadOnlyList<AncientDialogue>>();
  foreach(var story in Stories){
   if(story.Key=="ANY")continue;
   byHero[story.Key]=new[]{Script(story.Value)};
  }
  return new AncientDialogueSet{FirstVisitEverDialogue=null,CharacterDialogues=byHero,AgnosticDialogues=new[]{Script(Stories["ANY"])}};
 }
 static AncientDialogue Script((string who,string text)[] story)=>new AncientDialogue(Enumerable.Repeat("",story.Length-1).ToArray());
 public override IEnumerable<CharacterModel> AnyCharacterDialogueBlacklist=>ModelDb.AllCharacters.Where(c=>Stories.ContainsKey(c.Id.Entry));
 internal static readonly Dictionary<string,(string who,string text)[]> Stories=new(){
  ["IRONCLAD"]=new[]{("ancient","被驱使的可怜虫，暂时歇息下吧？"),("char","不能……停下……！"),("ancient","唉……拿上这个吧，能减少一些痛苦"),("ancient","……再见")},
  ["SILENT"]=new[]{("ancient","一个年轻的猎手！我喜欢你的风格！"),("char","…………"),("ancient","是那种沉默的类型啊，我见过你的姐妹，她们曾想过争夺我的猎物"),("ancient","嘴上沉默着，选的到不含糊")},
  ["DEFECT"]=new[]{("ancient","一个机器人？你装有杀虫剂吗？"),("char","<询问的滴滴声>"),("ancient","你的朋友？虫子堆可翻不出来构装体"),("ancient","杀虫机器人！哈哈")},
  ["REGENT"]=new[]{("char","虫子？虫女？虫女士！抱歉……"),("ancient","一个外来者，真少见，没关系，我早习惯了"),("char","这些真的有用吗？我有点担心"),("ancient","把它武器给我吧，我给它添上一些彩头，放心"),("ancient","会有虫大突破的")},
  ["NECROBINDER"]=new[]{("ancient","一具骷髅？没有甲壳如何防身？快过来"),("char","这能杀死……建筑师吗！？"),("ancient","这能让你杀到他跟前"),("ancient","只余下仇恨的气息……")},
  ["ANY"]=new[]{("ancient","留意脚下，前面没那么通畅"),("char","（玩家询问如何通过）"),("ancient","交给我就好了"),("ancient","一路顺风")},
 };
 internal string Role=>Stories.ContainsKey(Owner.Character.Id.Entry)?Owner.Character.Id.Entry:"ANY";
 internal string Welcome=>Stories[Role].First(x=>x.who=="ancient").text;
 public override List<(string,string)> Localization {
  get {
   var loc=new List<(string,string)>{("title",Person),("epithet","杀虫专家"),("pages.INITIAL.description",Intro),("pages.DONE.description","希拉将薄翅放回桌上，朝巢穴深处扬了扬下巴。")};
   foreach(var pair in Stories){
    var story=pair.Value;
    for(int i=0;i<story.Length-1;i++){
     string key=$"talk.{pair.Key}.0-{i}r";
     loc.Add((key+"."+story[i].who,story[i].text));
     if(i<story.Length-2)loc.Add((key+".next","继续"));
    }
    loc.Add(("farewell."+pair.Key,story[^1].text));
   }
   return loc;
  }
 }
}
[HarmonyPatch(typeof(NEventRoom),"RefreshEventState")]
static class ShilaFarewell {
 static void Postfix(NEventRoom __instance,EventModel __0){
  if(__0 is not BugslayerExpert model||!model.IsFinished||__instance.Layout is not NAncientEventLayout layout)return;
  var line=new AncientDialogueLine(""){Speaker=AncientDialogueSpeaker.Ancient,LineText=new MegaCrit.Sts2.Core.Localization.LocString("ancients",model.Id.Entry+".farewell."+model.Role)};
  layout.SetDialogue(new[]{line});
  AccessTools.Method(typeof(NAncientEventLayout),"SetDialogueLineAndAnimate").Invoke(layout,new object[]{0});
  Godot.GD.Print("[BugslayerLegacy] farewell="+model.Role);
 }
}

[HarmonyPatch(typeof(EventModel),nameof(EventModel.CreateBackgroundScene))]
static class Stage {
 static Godot.PackedScene scene;
 [HarmonyPriority(Priority.First)]
 static bool Prefix(EventModel __instance,ref Godot.PackedScene __result){
  if(__instance is not BugslayerExpert)return true;
  if(scene==null){
   using var img=new Godot.Image();
   bool legacy=File.Exists(Entry.FileAt("anime.flag"));
   string file=legacy?"art.png":"workshop.png";
   Godot.GD.Print("[BugslayerLegacy] background="+file);
   if(img.LoadPngFromBuffer(File.ReadAllBytes(Entry.FileAt(file)))!=Godot.Error.Ok)throw new InvalidDataException(file);
   int w=img.GetWidth(),h=img.GetHeight()/2;
   using var half=img.GetRegion(new Godot.Rect2I(0,legacy?h+1:0,w,legacy?h-2:img.GetHeight()));
   var root=new Godot.Control{Name="BugslayerStage",Size=new Godot.Vector2(1920,1080),MouseFilter=Godot.Control.MouseFilterEnum.Ignore};
   var bg=new Godot.ColorRect{Position=new Godot.Vector2(-800,-500),Size=new Godot.Vector2(3800,2200),Color=new Godot.Color("100f15"),MouseFilter=Godot.Control.MouseFilterEnum.Ignore};
   root.AddChild(bg);bg.Owner=root;
   var art=new Godot.TextureRect{Texture=Godot.ImageTexture.CreateFromImage(half),Size=new Godot.Vector2(1920,1080),Position=Godot.Vector2.Zero,ExpandMode=Godot.TextureRect.ExpandModeEnum.IgnoreSize,MouseFilter=Godot.Control.MouseFilterEnum.Ignore};
   root.AddChild(art);art.Owner=root;
   var packed=new Godot.PackedScene();
   var err=packed.Pack(root);root.Free();
   if(err!=Godot.Error.Ok)throw new InvalidOperationException(err.ToString());
   scene=packed;
  }
  __result=scene;return false;
 }
}
[HarmonyPatch(typeof(NMapScreen),nameof(NMapScreen.Open))]
static class TestButton {
 static WeakReference<RunState> last; static RunState used {get=>last!=null&&last.TryGetTarget(out var v)?v:null;set=>last=value==null?null:new WeakReference<RunState>(value);}
 static void Postfix(NMapScreen __instance){
  var map=__instance;
  var run=RunManager.Instance.DebugOnlyGetState();
  TestGuard.Show(map);if(RelicLab.Installed){RelicLab.Show(map);return;}
  var b=map.GetNodeOrNull<Godot.Button>("BugslayerTest");
  if(b!=null)b.Visible=false;
  if(!File.Exists(Entry.FileAt("test.flag"))||run==null||run.Players.Count!=1||run.CurrentActIndex!=0||run==used)return;
  if(b==null){
   b=new Godot.Button{Name="BugslayerTest",Text="测试 · 杀虫专家",Position=new Godot.Vector2(38,145),CustomMinimumSize=new Godot.Vector2(245,58),ZIndex=50,TooltipText="直接进入先古之民房间，会改变当前测试局"};
   map.AddChild(b);
   b.AddThemeFontSizeOverride("font_size",23);
   var label=map.FindChildren("*","Label",true,false).OfType<Godot.Label>().FirstOrDefault();
   if(label!=null)b.AddThemeFontOverride("font",label.GetThemeFont("font"));
   b.Pressed+=()=>Start(map,b);
  }
  b.Visible=true;b.Disabled=false;
 }
 static async void Start(NMapScreen map,Godot.Button b){
  var run=RunManager.Instance.DebugOnlyGetState();
  if(run==null||used==run||run.CurrentActIndex!=0||run.Players.Count!=1||!map.IsOpen||map.IsTraveling||!map.IsTravelEnabled||MegaCrit.Sts2.Core.Combat.CombatManager.Instance.IsInProgress)return;
  try{
   var expert=ModelDb.AncientEvent<BugslayerExpert>();
   used=run;b.Disabled=true;b.Visible=false;
   map.Close(false);
   var result=new AncientConsoleCmd().Process(run.Players[0],new[]{expert.Id.Entry});
   if(!result.success){used=null;throw new InvalidOperationException(result.msg);}
   Selection.Reserve(run);
   if(result.task!=null)await result.task;
  }catch(Exception ex){Godot.GD.PushError("[BugslayerLegacy] "+ex);}
 }
}
[Pool(typeof(EventRelicPool))]
public sealed class SwarmCore:CustomRelicModel {
 public const string Text="每回合开始时，获得1点额外能量，并将1张黏液洗入抽牌堆。每当你洗牌时，再将2张黏液洗入抽牌堆。";
 public override RelicRarity Rarity=>RelicRarity.Ancient;
 protected override string IconBaseName=>"pollinous_core";
 public override List<(string,string)> Localization=>new RelicLoc("虫群核心",Text,"它还在跳。",Array.Empty<(string,string)>());
 public override async Task AfterEnergyReset(Player p){
  if(p!=Owner)return;
  await PlayerCmd.GainEnergy(1,p);
  var state=p.Creature.CombatState;
  if(state!=null)await CardPileCmd.AddGeneratedCardToCombat(state.CreateCard<Slimed>(p),PileType.Draw,p,CardPilePosition.Random);
 }
 public override async Task AfterShuffle(PlayerChoiceContext ctx,Player p){
  if(p!=Owner)return;
  var state=p.Creature.CombatState;
  if(state!=null)for(int i=0;i<2;i++)await CardPileCmd.AddGeneratedCardToCombat(state.CreateCard<Slimed>(p),PileType.Draw,p,CardPilePosition.Random);
 }
}
[Pool(typeof(EventRelicPool))]
public sealed class DeepClean:CustomRelicModel {
 public const string Text="获得时，从牌组中移除1张牌，然后选择2张牌升级。";
 public override RelicRarity Rarity=>RelicRarity.Ancient;
 protected override string IconBaseName=>"whetstone";
 public override bool HasUponPickupEffect=>true;
 public override List<(string,string)> Localization=>new RelicLoc("高级消杀",Text,"先去掉累赘，再磨亮锋刃。",Array.Empty<(string,string)>());
 public override async Task AfterObtained(){
  int count=Math.Min(1,Owner.Deck.Cards.Count(c=>c.IsRemovable));
  if(count>0){
   var chosen=await CardSelectCmd.FromDeckForRemoval(Owner,new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt,count),null);
   await CardPileCmd.RemoveFromDeck(chosen.ToList(),true);
  }
  int n=Math.Min(2,Owner.Deck.Cards.Count(c=>c.IsUpgradable));
  if(n>0){
   var picks=await CardSelectCmd.FromDeckForUpgrade(Owner,new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt,n));
   foreach(var card in picks.ToList())CardCmd.Upgrade(card,CardPreviewStyle.EventLayout);
  }
 }
}
[Pool(typeof(EventRelicPool))]
public sealed class HuntersLegacy:CustomRelicModel {
 public const string Text="在地图上标记虫类战斗。此类战斗开始时，给予所有敌人1层虚弱和1层易伤。击败特定虫类可获得战利品。";
 public override RelicRarity Rarity=>RelicRarity.Ancient;
 protected override string IconBaseName=>"snecko_skull";
 public override List<(string,string)> Localization=>new RelicLoc("杀手传承",Text,"皮革上密密麻麻地刻着虫群的弱点。",Array.Empty<(string,string)>());
 public override async Task BeforeCombatStart(){
  var enemies=Owner.Creature.CombatState.Enemies.ToArray();
  if(!enemies.Any(c=>Hunt.IsBug(c.Monster?.GetType().Name)))return;
  var ctx=new BlockingPlayerChoiceContext();
  await PowerCmd.Apply<WeakPower>(ctx,enemies,1,Owner.Creature,null,false);
  await PowerCmd.Apply<VulnerablePower>(ctx,enemies,1,Owner.Creature,null,false);
 }
 public override bool TryModifyRewards(Player player,List<Reward> rewards,AbstractRoom room){
  if(player!=Owner||room is not CombatRoom fight||fight.RoomType is not (RoomType.Elite or RoomType.Monster))return false;
  var prize=Hunt.Prize(fight.Encounter);if(prize=="千足之节"&&player.RunState.Players.Count>1)prize="千足之核";
  if(prize==null)return false;
  if(prize=="安父之息"){
   if(rewards.OfType<PotionReward>().Any(x=>x.Potion is HardShell))return false;
   rewards.Add(new PotionReward(ModelDb.Potion<HardShell>().ToMutable(),player));return true;
  }
  RelicModel relic=prize switch{
   "蟑螂皮囊"=>ModelDb.Relic<RoachSkin>(),"地下甲壳"=>ModelDb.Relic<BurrowShell>(),"赃物袋"=>ModelDb.Relic<LootPouch>(),
   "蜂群印记"=>ModelDb.Relic<SwarmSigil>(),"千足之核"=>ModelDb.Relic<MillipedeHeart>(),"千足之节"=>ModelDb.Relic<DormantCore>(),"微光之茧"=>ModelDb.Relic<GlimmerCocoon>(),"猎杀本能"=>ModelDb.Relic<KillerInstinct>(),_=>null};
  if(relic==null||player.Relics.Any(x=>x.Id==relic.Id)||rewards.OfType<RelicReward>().Any(x=>x.Relic?.Id==relic.Id))return false;
  var gift=new RelicReward(relic.ToMutable(),player);
  int slot=fight.RoomType==RoomType.Elite?rewards.FindIndex(x=>x is RelicReward):-1;
  if(slot>=0)rewards[slot]=gift;else rewards.Add(gift);
  return true;
 }
}
public abstract class TrophyRelic:CustomRelicModel {
 public override RelicRarity Rarity=>RelicRarity.Event;
 protected abstract string NameZh{get;}
 protected abstract string Effect{get;}
 public override List<(string,string)> Localization=>new RelicLoc(NameZh,Effect,"杀虫专家的狩猎战利品。",Array.Empty<(string,string)>());
}
[Pool(typeof(EventRelicPool))]
public sealed class RoachSkin:TrophyRelic {
 protected override string NameZh=>"蟑螂皮囊";
 protected override string Effect=>"每场战斗第一次因单次攻击损失超过9点生命时，将该次生命损失限制为9点。";
 protected override string IconBaseName=>"anchor";
 bool spent;
 public override Task BeforeCombatStart(){spent=false;return Task.CompletedTask;}
 public override decimal ModifyHpLostAfterOstyLate(Creature target,decimal amount,ValueProp props,Creature dealer,CardModel source)
 =>!spent&&target==Owner.Creature&&dealer?.IsEnemy==true&&amount>9?9:amount;
 public override Task AfterModifyingHpLostAfterOsty(){spent=true;Flash();return Task.CompletedTask;}
}
[Pool(typeof(EventRelicPool))]
public sealed class BurrowShell:TrophyRelic {
 protected override string NameZh=>"地下甲壳";
 protected override string Effect=>"保留前3回合结束时的格挡。前3回合每次受到未格挡伤害时，随机将2张眩晕加入抽牌堆。";
 protected override string IconBaseName=>"oddly_smooth_stone";
 public override bool ShouldClearBlock(Creature c)=>c!=Owner.Creature||Owner.PlayerCombatState==null||Owner.PlayerCombatState.TurnNumber>4;
 public override async Task AfterDamageReceived(PlayerChoiceContext ctx,Creature target,DamageResult result,ValueProp props,Creature dealer,CardModel source){
  if(target!=Owner.Creature||result.UnblockedDamage<=0||target.CombatState==null||Owner.PlayerCombatState==null||Owner.PlayerCombatState.TurnNumber>3||!target.IsAlive)return;
  Flash();
  for(int i=0;i<2;i++)await CardPileCmd.AddGeneratedCardToCombat(target.CombatState.CreateCard<Dazed>(Owner),PileType.Draw,Owner,CardPilePosition.Random);
 }
}
[Pool(typeof(EventRelicPool))]
public sealed class LootPouch:TrophyRelic {
 protected override string NameZh=>"赃物袋";
 protected override string Effect=>"接下来2场战斗胜利时各额外获得25金币。";
 protected override string IconBaseName=>"signet_ring";
 [SavedProperty] public int PaidBattles{get;set;}
 public override bool IsUsedUp=>PaidBattles>=2;
 public override bool ShowCounter=>true;
 public override int DisplayAmount=>Math.Max(0,2-PaidBattles);
 public override async Task AfterCombatVictory(CombatRoom room){if(IsUsedUp)return;PaidBattles++;InvokeDisplayAmountChanged();Flash();await PlayerCmd.GainGold(25,Owner,false);}
}
[Pool(typeof(EventRelicPool))]
public sealed class SwarmSigil:TrophyRelic {
 protected override string NameZh=>"蜂群印记";
 protected override string Effect=>"每当你受到未被格挡的攻击伤害时，攻击者失去1点力量，持续至战斗结束。";
 protected override string IconBaseName=>"toxic_egg";
 public static IEnumerable<Creature> Hits(Creature owner,Creature attacker,IEnumerable<List<DamageResult>> hits){
  if(owner==null||owner!=attacker)yield break;
  foreach(var group in hits)foreach(var hit in group)if(hit.Receiver!=null)yield return hit.Receiver;
 }
 public override async Task AfterDamageReceived(PlayerChoiceContext ctx,Creature target,DamageResult result,ValueProp props,Creature dealer,CardModel source){
  if(target!=Owner.Creature||dealer?.IsEnemy!=true||!dealer.IsAlive||result.UnblockedDamage<=0||!props.IsPoweredAttack())return;
  Flash();
  await PowerCmd.Apply<StrengthPower>(ctx,dealer,-1,Owner.Creature,null,false);
 }
}
public sealed class EchoReplay:CustomEnchantmentModel,ILocalizationProvider {
 public string LocTable=>"enchantments";
 public List<(string,string)> Localization=>new(){("title","重放"),("description","每当你打出这张牌时，额外打出1次。")};
 protected override string CustomIconPath=>ModelDb.Enchantment<Glam>().IconPath;
 public override bool CanEnchantCardType(CardType t)=>t is CardType.Attack or CardType.Skill or CardType.Power;
 public override int EnchantPlayCount(int count)=>count+1;
}
[Pool(typeof(EventRelicPool))]
public sealed class GlimmerCocoon:TrophyRelic {
 protected override string NameZh=>"微光之茧";
 protected override string Effect=>"每场战斗开始时，随机为1张可附魔的牌附加重放，持续本场战斗。";
 protected override string IconBaseName=>"frozen_egg";
 public override Task BeforeCombatStartLate(){
  var cards=Owner.PlayerCombatState.AllCards.Where(c=>c.Enchantment==null&&ModelDb.Enchantment<EchoReplay>().CanEnchant(c)).ToList();
  if(cards.Count>0){CardCmd.Enchant<EchoReplay>(Owner.RunState.Rng.CombatCardSelection.NextItem(cards),1);Flash();}
  return Task.CompletedTask;
 }
}
[Pool(typeof(EventRelicPool))]
public sealed class KillerInstinct:TrophyRelic {
 protected override string NameZh=>"猎杀本能";
 protected override string Effect=>"每打出10张牌，获得1点力量和1点敏捷，持续至战斗结束。";
 protected override string IconBaseName=>"vajra";
 [SavedProperty] public int ProgressCount{get;set;}
 public override bool ShowCounter=>true;
 public override int DisplayAmount=>ProgressCount;
 public override async Task AfterCardPlayed(PlayerChoiceContext ctx,CardPlay play){
  if(play.Player!=Owner)return;
  ProgressCount=(ProgressCount+1)%10;InvokeDisplayAmountChanged();
  if(ProgressCount!=0)return;
  Flash();
  await PowerCmd.Apply<StrengthPower>(ctx,Owner.Creature,1,Owner.Creature,null,false);
  await PowerCmd.Apply<DexterityPower>(ctx,Owner.Creature,1,Owner.Creature,null,false);
 }
}
[Pool(typeof(EventRelicPool))]
public sealed class DormantCore:TrophyRelic {
 protected override string NameZh=>"千足之节";
 protected override string Effect=>"仅一次，战斗中受到致命伤害时进入沉眠，免疫生命损失。沉眠期间只能打出技能牌。再过1个完整回合后醒来，恢复最大生命值的50%。";
 protected override string IconBaseName=>"cracked_core";
 [SavedProperty] public bool Spent{get;set;}
 int sleep;
 public override bool IsUsedUp=>Spent&&sleep==0;
 public override bool ShouldDieLate(Creature c)=>c!=Owner.Creature||c.CombatState==null||Spent;
 public override async Task AfterPreventingDeath(Creature c){
  if(c!=Owner.Creature||Spent)return;
  Spent=true;sleep=2;Flash();await CreatureCmd.SetCurrentHp(c,1);
 }
 public override decimal ModifyHpLostAfterOstyLate(Creature c,decimal loss,ValueProp props,Creature dealer,CardModel source)=>sleep>0&&c==Owner.Creature?0:loss;
 public override bool ShouldPlay(CardModel c,AutoPlayType type)=>sleep==0||c.Owner!=Owner||c.Type==CardType.Skill;
 async Task Wake(){sleep=0;await CreatureCmd.Heal(Owner.Creature,Math.Ceiling(Owner.Creature.MaxHp*.5m),true);}
 public override async Task AfterPlayerTurnStartLate(PlayerChoiceContext ctx,Player p){
  if(p!=Owner||sleep==0)return;
  if(sleep==1)await Wake();else sleep=1;
 }
 public override async Task AfterCombatVictory(CombatRoom room){if(sleep>0)await Wake();}
}
[Pool(typeof(EventRelicPool))]
public sealed class MillipedeHeart:TrophyRelic {
 protected override string NameZh=>"千足之核";
 protected override string Effect=>"每场战斗限1次。死亡时，若仍有队友存活，跳过下个回合，然后以最大生命值的30%复活。";
 protected override string IconBaseName=>"cracked_core";
 ICombatState usedIn;
 int due;
 public override Task BeforeCombatStart(){usedIn=null;due=0;return Task.CompletedTask;}
 static bool Ally(ICombatState state,Player p)=>state.Players.Any(x=>x!=p&&x.Creature.IsAlive);
 internal bool Arm(Player p){
  var state=p.Creature.CombatState;
  if(state==null||!p.Creature.IsDead||!Ally(state,p))return false;
  if(usedIn==state)return due>0;
  usedIn=state;due=state.RoundNumber+2;Flash();return true;
 }
 internal async Task Revive(ICombatState state,Player p){
  if(usedIn!=state||due==0)return;
  if(!p.Creature.IsDead){due=0;return;}
  if(state.RoundNumber<due)return;
  due=0;
  if(Ally(state,p)){await CreatureCmd.Heal(p.Creature,Math.Ceiling(p.Creature.MaxHp*.30m),true);Flash();}
 }
}
[HarmonyPatch(typeof(CombatManager),"RemoveDeadPlayerCardsFromCombat")]
static class HeartKeepDeck {
 static bool Prefix(Player __1,ref Task __result){
  if(__1.RunState.Players.Count<=1||__1.GetRelic<MillipedeHeart>()?.Arm(__1)!=true)return true;
  __result=Task.CompletedTask;return false;
 }
}
[HarmonyPatch(typeof(MegaCrit.Sts2.Core.Hooks.Hook),"BeforeSideTurnStart")]
static class HeartReturn {
 static void Postfix(ICombatState __0,CombatSide __1,ref Task __result){
  if(__1==CombatSide.Player&&__0.Players.Count>1)__result=Check(__result,__0);
 }
 static async Task Check(Task prior,ICombatState state){
  await prior;
  foreach(var p in state.Players)if(p.GetRelic<MillipedeHeart>() is MillipedeHeart heart)await heart.Revive(state,p);
 }
}
[Pool(typeof(EventPotionPool))]
public sealed class HardShell:CustomPotionModel {
 public override PotionRarity Rarity=>PotionRarity.Event;
 public override PotionUsage Usage=>PotionUsage.CombatOnly;
 public override TargetType TargetType=>TargetType.Self;
 public override string CustomPackedImagePath=>"res://images/atlases/potion_atlas.sprites/block_potion.tres";
 public override string CustomPackedOutlinePath=>"res://images/atlases/potion_outline_atlas.sprites/block_potion.tres";
 public override string CustomLargeImagePath=>"res://images/potions/large/block_potion.png";
 public const string Text="获得16点格挡。若在第1回合使用，本回合每当你完全格挡一次攻击，使攻击者眩晕1回合。首领战中无法触发眩晕。";
 public override List<(string,string)> Localization=>new PotionLoc("安父之息",Text,Array.Empty<(string,string)>());
 protected override async Task OnUse(PlayerChoiceContext ctx,Creature target){
  await CreatureCmd.GainBlock(Owner.Creature,16m,ValueProp.Unpowered,null,false);
  if(Owner.PlayerCombatState.TurnNumber==1)await PowerCmd.Apply<ShellGuardPower>(ctx,Owner.Creature,1,Owner.Creature,null,false);
 }
}
public sealed class ShellGuardPower:CustomPowerModel {
 public override PowerType Type=>PowerType.Buff;
 public override PowerStackType StackType=>PowerStackType.Single;
 public override string CustomPackedIconPath=>"res://images/atlases/power_atlas.sprites/dexterity_power.tres";
 public override string CustomBigIconPath=>"res://images/powers/dexterity_power.png";
 public override List<(string,string)> Localization=>new PowerLoc("安父之息","完全格挡攻击后眩晕攻击者。首领免疫。","完全格挡攻击后眩晕攻击者。",Array.Empty<(string,string)>());
 public override async Task AfterAttack(PlayerChoiceContext ctx,AttackCommand attack){
  var enemy=attack.Attacker;
  if(enemy==null||!enemy.IsEnemy||!enemy.IsAlive||enemy.IsStunned||Owner.CombatState.Encounter.RoomType==RoomType.Boss)return;
  var hits=attack.Results.SelectMany(r=>r).Where(d=>d.Receiver==Owner).ToList();
  if(hits.Count>0&&hits.All(d=>d.WasFullyBlocked)&&hits.Any(d=>d.BlockedDamage>0))await CreatureCmd.Stun(enemy);
 }
 public override async Task AfterSideTurnEndLate(PlayerChoiceContext ctx,CombatSide side,IEnumerable<Creature> team){
  if(side==CombatSide.Enemy)await PowerCmd.Remove(this);
 }
}


[HarmonyPatch(typeof(NAncientEventLayout),"OnSetupComplete")]
static class Layout {
 // NAncientEventLayout.InitializeVisuals creates and animates the real NAncientNameBanner.
 static void Decorate(NAncientEventLayout layout,Godot.Control content,Godot.Control dialogue,Godot.Control options,AncientEventModel model,Godot.Control banner){
  if(layout.GetNodeOrNull<Godot.Control>("ShilaSpeech")!=null)return;
  var ignore=Godot.Control.MouseFilterEnum.Ignore;
  var font=new Godot.SystemFont{FontNames=new[]{"Microsoft YaHei","SimHei","Noto Sans CJK SC"}};
  var header=new Godot.Control{Name="ShilaName",MouseFilter=ignore,Size=new Godot.Vector2(760,134),ZIndex=5};
  layout.AddChild(header);
  var title=banner?.GetNodeOrNull<Godot.RichTextLabel>("%Title");
  var subtitle=banner?.GetNodeOrNull<Godot.Label>("%Epithet");
  void Line(string text,int y,int size,string color,Godot.Font faceFont){
   var label=new Godot.Label{Text=text,MouseFilter=ignore,Position=new Godot.Vector2(0,y),
    Size=new Godot.Vector2(760,size+12),HorizontalAlignment=Godot.HorizontalAlignment.Center,VerticalAlignment=Godot.VerticalAlignment.Center};
   label.AddThemeFontOverride("font",faceFont??font);label.AddThemeFontSizeOverride("font_size",size);
   label.AddThemeColorOverride("font_color",new Godot.Color(color));
   label.AddThemeColorOverride("font_outline_color",new Godot.Color("211821"));
   label.AddThemeConstantOverride("outline_size",size>35?10:7);header.AddChild(label);
  }
  Line(BugslayerExpert.Person,0,72,"ffda78",title?.GetThemeFont("normal_font"));
  Line("杀虫专家",83,34,"9ed8df",subtitle?.GetThemeFont("font"));
  if(banner!=null)banner.Visible=false;
  string lastState=null;
  var fallback=new Godot.Panel{Name="ShilaSpeech",MouseFilter=ignore,Size=new Godot.Vector2(896,82),ZIndex=4,Visible=false};
  layout.AddChild(fallback);
  var style=new Godot.StyleBoxFlat{BgColor=new Godot.Color("382337f2"),CornerRadiusTopLeft=20,CornerRadiusTopRight=20,CornerRadiusBottomLeft=20,CornerRadiusBottomRight=20};
  fallback.AddThemeStyleboxOverride("panel",style);
  var face=new Godot.TextureRect{Texture=Art.Get("icons",11,96),Position=new Godot.Vector2(-63,7),Size=new Godot.Vector2(68,68),ExpandMode=Godot.TextureRect.ExpandModeEnum.IgnoreSize,MouseFilter=ignore};
  fallback.AddChild(face);
  var msg=new Godot.Label{Text=((BugslayerExpert)model).Welcome,MouseFilter=ignore,Position=new Godot.Vector2(27,3),
   Size=new Godot.Vector2(850,76),VerticalAlignment=Godot.VerticalAlignment.Center};
  msg.AddThemeFontOverride("font",font);msg.AddThemeFontSizeOverride("font_size",28);
  msg.AddThemeColorOverride("font_color",new Godot.Color("fff5df"));fallback.AddChild(msg);
  void Place(){
   if(!Godot.GodotObject.IsInstanceValid(fallback)||!fallback.IsInsideTree()||!Godot.GodotObject.IsInstanceValid(content))return;
   var rect=layout.GetGlobalRect();
   if(rect.Size.X<1||rect.Size.Y<1)return;
   float scale=Math.Min(rect.Size.X/1920f,rect.Size.Y/1080f);
   var central=rect.Position.X+rect.Size.X*.5f;
   bool live=Godot.GodotObject.IsInstanceValid(dialogue)&&dialogue.IsVisibleInTree()&&dialogue.GetChildCount()>0;
   bool hasOptions=Godot.GodotObject.IsInstanceValid(options)&&options.IsVisibleInTree()&&options.GetChildCount()>0;
   fallback.Visible=!live&&hasOptions&&!model.IsFinished;
   float top=rect.Position.Y+rect.Size.Y*.57f;
   if(hasOptions)top=options.GetGlobalRect().Position.Y;
   if(live)top=Math.Min(top,dialogue.GetGlobalRect().Position.Y);
   fallback.Scale=Godot.Vector2.One*scale;
   fallback.GlobalPosition=new Godot.Vector2(central-448*scale,top-103*scale);
   float headerTop=Math.Clamp(top-(fallback.Visible?248:145)*scale,rect.Position.Y+rect.Size.Y*.30f,rect.Position.Y+rect.Size.Y*.38f);
   header.Scale=Godot.Vector2.One*scale;
   header.GlobalPosition=new Godot.Vector2(central-380*scale,headerTop);
   header.Visible=!model.IsFinished&&layout.IsVisibleInTree();
   if(!hasOptions||!header.Visible)return;
   var state=new List<string>();
   foreach(var node in options.FindChildren("*","",true,false).OfType<NEventOptionButton>()){
    if(node.IsVisibleInTree())state.Add(ShilaButtons.Bind(node));
   }
   string current=string.Join(", ",state);
   if(current!=lastState){lastState=current;Godot.GD.Print("[BugslayerLegacy] Shila header="+header.IsVisibleInTree()+" offers="+current);}

  }
  void QueuePlace()=>Godot.Callable.From(Place).CallDeferred();
  layout.Resized+=QueuePlace;content.Resized+=QueuePlace;
  if(dialogue!=null)dialogue.Resized+=QueuePlace;
  if(options!=null)options.Resized+=QueuePlace;
  var timer=new Godot.Timer{WaitTime=.2,OneShot=false};
  fallback.AddChild(timer);timer.Timeout+=Place;timer.Start();QueuePlace();
 }

 static void Postfix(NAncientEventLayout __instance,AncientEventModel ____ancientEvent,Godot.Control ____contentContainer,Godot.Control ____ancientBgContainer,Godot.Control ____dialogueContainer,Godot.Control ____ancientNameBanner,Godot.Control ____optionsContainer){
  if(____ancientEvent is not BugslayerExpert)return;
  var layout=__instance;var content=____contentContainer;var bg=____ancientBgContainer;
  void Fit(){
   if(!Godot.GodotObject.IsInstanceValid(layout)||!layout.IsInsideTree()||!Godot.GodotObject.IsInstanceValid(content))return;
   var view=layout.GetViewportRect().Size;
   if(view.X<1||view.Y<1)return;
   var origin=layout.GetGlobalRect().Position;
   var size=layout.GetGlobalRect().Size;
   if(size.X<1||size.Y<1){size=view;origin=Godot.Vector2.Zero;}
   float scale=Math.Max(size.X/1920f,size.Y/1080f);
   bg.PivotOffset=Godot.Vector2.Zero;
   bg.Scale=Godot.Vector2.One*scale;
   bg.GlobalPosition=origin+(size-new Godot.Vector2(1920,1080)*scale)*.5f;
   var csize=content.Size;
   if(csize.X<1||csize.Y<1)return;
   float factor=Math.Min(1f,Math.Min(size.X*.70f/csize.X,size.Y*.49f/csize.Y));
   content.PivotOffset=Godot.Vector2.Zero;
   content.Scale=Godot.Vector2.One*factor;
   content.GlobalPosition=origin+new Godot.Vector2((size.X-csize.X*factor)*.5f,size.Y*.963f-csize.Y*factor);
  }
  void Later()=>Godot.Callable.From(Fit).CallDeferred();
  layout.Resized+=Later;content.Resized+=Later;Later();
  Decorate(layout,content,____dialogueContainer,____optionsContainer,____ancientEvent,____ancientNameBanner);
 }
}
static class Hunt {
 public static bool IsBug(string n)=>n is "BowlbugEgg" or "BowlbugNectar" or "BowlbugRock" or "BowlbugSilk" or "ShrinkerBeetle" or "SlumberingBeetle" or "LouseProgenitor" or "Myte" or "ThievingHopper" or "DecimillipedeSegmentBack" or "DecimillipedeSegmentMiddle" or "DecimillipedeSegmentFront" or "DecimillipedeSegment" or "Entomancer" or "HunterKiller" or "TheObscura" or "Exoskeleton" or "Tunneler" or "FuzzyWurmCrawler" or "Ovicopter" or "PhrogParasite" or "Flyconid" or "Wriggler" or "TheInsatiable";
 public static string Name(EncounterModel e)=>e?.GetType().Name;
 public static string Label(string n)=>n switch{
 "BowlbugsNormal" or "BowlbugsWeak"=>"盛碗虫群",
 "ExoskeletonsNormal" or "ExoskeletonsWeak"=>"外骨骼虫",
 "TunnelerNormal" or "TunnelerWeak"=>"地道虫",
 "ThievingHopperWeak"=>"偷窃草蜢","DecimillipedeElite"=>"残杀千足虫",
 "EntomancerElite"=>"蜂群术士","TheObscuraNormal"=>"胧光怪","HunterKillerNormal"=>"猎人杀手",
 "ShrinkerBeetleWeak"=>"缩小甲虫","SlumberingBeetleNormal"=>"熟睡甲虫","LouseProgenitorNormal"=>"虱虫之祖","MytesNormal"=>"异螨","FuzzyWurmCrawlerWeak"=>"毛绒伏地虫","OvicopterNormal"=>"直飞产卵虫","PhrogParasiteElite"=>"异蛙寄生虫","FlyconidNormal"=>"飞蝇菌子","TheInsatiableBoss"=>"无厌沙虫",_=>null};
 public static string Trophy(string n)=>n switch{
 "Exoskeleton"=>"蟑螂皮囊","Tunneler"=>"地下甲壳","ThievingHopper"=>"赃物袋","Entomancer"=>"蜂群印记","HunterKiller"=>"猎杀本能","TheObscura"=>"微光之茧","BowlbugRock"=>"安父之息",
 _ when n!=null&&n.StartsWith("DecimillipedeSegment",StringComparison.Ordinal)=>"千足之节",_=>null};
 public static string Prize(EncounterModel e){
  if(e==null||!e.HaveMonstersBeenGenerated)return null;
  return e.MonstersWithSlots.Select(m=>Trophy(m.Item1.GetType().Name)).FirstOrDefault(s=>s!=null);
 }
}
[HarmonyPatch(typeof(NMapScreen),nameof(NMapScreen.Open))]
static class HuntMap {
 static void Postfix(NMapScreen __instance){
  var map=__instance;
  Godot.Callable.From(()=>{try{if(Godot.GodotObject.IsInstanceValid(map)&&map.IsOpen)Refresh(map);}catch(Exception e){Godot.GD.PushWarning("[BugslayerLegacy] map: "+e.Message);}}).CallDeferred();
 }
 public static Dictionary<MapPoint,HashSet<(int,int)>> Routes(MapPoint start){
  var states=new Dictionary<MapPoint,HashSet<(int,int)>>();
  var todo=new Queue<(MapPoint,int,int)>();
  foreach(var child in start.Children)todo.Enqueue((child,0,0));
  while(todo.Count>0){
   var (p,n,e)=todo.Dequeue();
   if(!states.TryGetValue(p,out var set))states[p]=set=new();
   if(!set.Add((n,e)))continue;
   foreach(var child in p.Children){
    todo.Enqueue((child,n+(p.PointType==MapPointType.Monster?1:0),e+(p.PointType==MapPointType.Elite?1:0)));
    if(p.PointType==MapPointType.Unknown)todo.Enqueue((child,n+1,e));
   }
  }
  return states;
 }
 static void Refresh(NMapScreen map){
  var run=RunManager.Instance.DebugOnlyGetState();
  if(run==null||run.Players.Count!=1)return;
  var nodes=(Dictionary<MapCoord,NMapPoint>)AccessTools.Field(typeof(NMapScreen),"_mapPointDictionary").GetValue(map);
  var has=run.Players[0].GetRelic<HuntersLegacy>()!=null;
  var start=run.CurrentMapPoint??run.Map.StartingMapPoint;
  var routes=has&&start!=null?Routes(start):null;
  var r=(RoomSet)AccessTools.Field(typeof(ActModel),"_rooms").GetValue(run.Act);
  foreach(var node in nodes.Values){
   if(node.TooltipText?.StartsWith("杀手传承 · ")==true||node.TooltipText?.StartsWith("路线未定 · ")==true)node.TooltipText="";
   var badge=node.GetNodeOrNull<Godot.Control>("BugslayerBadge");
   if(badge!=null)badge.Visible=false;
   if(routes==null||node.Point==null||!routes.TryGetValue(node.Point,out var states))continue;
   var type=node.Point.PointType;
   if(type is not (MapPointType.Monster or MapPointType.Elite or MapPointType.Boss))continue;
   var candidates=new Dictionary<string,EncounterModel>();
   var others=new Dictionary<string,EncounterModel>();
   bool maybe=false;
   foreach(var (n,e) in states){
    var pool=type==MapPointType.Elite?r.eliteEncounters:r.normalEncounters;
    int index=type==MapPointType.Elite?r.eliteEncountersVisited+e:r.normalEncountersVisited+n;
    var encounter=type==MapPointType.Boss?r.Boss:(pool.Count>0?pool[index%pool.Count]:null);
    string title=Hunt.Label(Hunt.Name(encounter));
    if(title==null){
     maybe=true;
     if(encounter!=null){
      string label=Hunt.Name(encounter);
      try{label=encounter.Title.GetFormattedText();}catch{}
      others[label??Hunt.Name(encounter)]=encounter;
     }
    }else candidates[title]=encounter;
   }
   var info=string.Join("\n\n",others.Select(k=>Info(k.Key,k.Value)));
   if(candidates.Count==0){
    if(others.Count>0)node.TooltipText="杀手传承 · "+(others.Count>1?"候选遭遇":"战斗情报")+"\n"+info;
    continue;
   }
   badge??=Build(node);
   badge.Visible=true;
   badge.Position=new Godot.Vector2(node.Size.X*.78f-28,node.Size.Y*.18f-28);
   var entries=candidates.OrderBy(k=>k.Key,StringComparer.Ordinal).ToArray();
   bool uncertain=maybe||entries.Length>1;
   var face=badge.GetNode<Godot.TextureRect>("Face");
   face.Texture=Art.Get("bugs",Index(entries[0].Key),96);
   badge.GetNode<Godot.Label>("Uncertain").Visible=uncertain;
   badge.TooltipText=(uncertain?"路线未定 · 候选虫战":"杀手传承 · "+(type==MapPointType.Elite?"精英":type==MapPointType.Boss?"首领":"普通战斗"))+
    "\n"+string.Join("\n\n",entries.Select(k=>Info(k.Key,k.Value)))+(maybe?"\n\n其他可能遭遇\n"+info:"");
   node.TooltipText=badge.TooltipText;
  }
 }
 static readonly string[] titles={"盛碗虫群","外骨骼虫","地道虫","偷窃草蜢","残杀千足虫","蜂群术士","胧光怪","猎人杀手","缩小甲虫","熟睡甲虫","虱虫之祖","异螨","毛绒伏地虫","直飞产卵虫","异蛙寄生虫","飞蝇菌子"};
 public static int Index(string label)=>label=="无厌沙虫"?2:Math.Max(0,Array.IndexOf(titles,label));
 static string Info(string title,EncounterModel encounter){
  var details=new List<string>();var prizes=new HashSet<string>();
  try{
   foreach(var monster in encounter.AllPossibleMonsters.GroupBy(m=>m.Id).Select(g=>g.First())){
    var name=monster.GetType().Name;
    string drop=Hunt.Trophy(name);
    if(drop!=null)prizes.Add(drop);
    int lo=monster.MinInitialHp,hi=monster.MaxInitialHp;
    details.Add(monster.Title.GetFormattedText()+"  "+lo+(hi==lo?"":"–"+hi)+" HP");
   }
  }catch(Exception ex){Godot.GD.PushWarning("[BugslayerLegacy] preview "+title+": "+ex.Message);}
  string result=title;
  if(details.Count>0)result+="\n可能成员 · 基础生命\n"+string.Join("\n",details);
  if(prizes.Count>0)result+="\n悬赏 · "+string.Join(" / ",prizes)+(title=="盛碗虫群"?"（仅石型）":"");
  return result;
 }
 static Godot.Control Build(NMapPoint n){
  var c=new Godot.Control{Name="BugslayerBadge",Size=new Godot.Vector2(56,56),ZIndex=6,MouseFilter=Godot.Control.MouseFilterEnum.Pass};
  n.AddChild(c);
  c.Draw+=()=>{
   c.DrawCircle(new(28,28),27,new Godot.Color("241921"));
   c.DrawArc(new(28,28),26,0,MathF.Tau,36,new Godot.Color("ffd282"),2,true);
  };
  c.AddChild(new Godot.TextureRect{Name="Face",Position=new Godot.Vector2(3,3),Size=new Godot.Vector2(50,50),ExpandMode=Godot.TextureRect.ExpandModeEnum.IgnoreSize,MouseFilter=Godot.Control.MouseFilterEnum.Ignore});
  var q=new Godot.Label{Name="Uncertain",Text="?",Position=new Godot.Vector2(40,23),MouseFilter=Godot.Control.MouseFilterEnum.Ignore};
  q.AddThemeColorOverride("font_color",new Godot.Color("91fffe"));q.AddThemeColorOverride("font_outline_color",Godot.Colors.Black);
  q.AddThemeConstantOverride("outline_size",6);q.AddThemeFontSizeOverride("font_size",30);
  c.AddChild(q);
  return c;
 }
}


// Test-only, no save fields or changes to the actual character.
static class TestGuard {
 public static readonly bool Installed=File.Exists(Entry.FileAt("test.flag"));
 static bool enabled=!RelicLab.Installed;
 public static bool Allowed(bool test,NetGameType mode,int playerCount,bool active,bool leaving)
  =>test && mode==NetGameType.Singleplayer && playerCount==1 && active && !leaving;
 internal static RunState Solo(){
  if(!Installed)return null;
  var manager=RunManager.Instance;
  if(manager==null||!manager.IsInProgress||manager.IsCleaningUp||manager.IsAbandoned)return null;
  var run=manager.DebugOnlyGetState();
  if(run==null||!Allowed(Installed,manager.NetService.Type,run.Players.Count,manager.IsInProgress,manager.IsCleaningUp||manager.IsAbandoned))return null;
  return run;
 }
 public static bool Protect(Creature target){
  if(!enabled||!Installed||target==null||!target.IsPlayer)return false;
  var run=Solo();
  return run!=null&&ReferenceEquals(target,run.Players[0].Creature)&&target.CurrentHp>0;
 }
 static void Paint(Godot.Button b){
  b.Text=enabled?"测试无敌 · 开":"测试无敌 · 关";
  b.TooltipText=enabled?"点击关闭，测试受伤及濒死效果":"点击开启，免疫战斗伤害和常规生命损失";
  b.Modulate=enabled?new Godot.Color("85ffd1"):Godot.Colors.White;
 }
 public static void Show(NMapScreen map){
  if(!Installed)return;
  var button=map.GetNodeOrNull<Godot.Button>("BugslayerGuard");
  if(Solo()==null){if(button!=null)button.Visible=false;return;}
  if(button==null){
   button=new Godot.Button{Name="BugslayerGuard",Position=new Godot.Vector2(38,213),CustomMinimumSize=new Godot.Vector2(245,58),ZIndex=51};
   map.AddChild(button);
   button.AddThemeFontSizeOverride("font_size",23);
   var label=map.FindChildren("*","Label",true,false).OfType<Godot.Label>().FirstOrDefault();
   if(label!=null)button.AddThemeFontOverride("font",label.GetThemeFont("font"));
   button.Pressed+=()=>{
    if(!map.IsOpen||Solo()==null)return;
    enabled=!enabled;
    Paint(button);
    Godot.GD.Print("[BugslayerLegacy] guard="+enabled);
   };
  }
  button.Visible=true;Paint(button);
 }
}
[HarmonyPatch(typeof(MegaCrit.Sts2.Core.Hooks.Hook),"ModifyHpLost")]
static class PreventTestDamage {
 static bool Prepare()=>TestGuard.Installed;
 static bool Prefix(Creature __2,decimal __3,ref IEnumerable<AbstractModel> __8,ref decimal __result){
  if(__3<=0||!TestGuard.Protect(__2))return true;
  __8=Array.Empty<AbstractModel>();__result=0m;
  return false;
 }
}
[HarmonyPatch(typeof(CreatureCmd),"KillWithoutCheckingWinCondition")]
static class PreventTestDeath {
 static bool Prepare()=>TestGuard.Installed;
 static bool Prefix(Creature __0,bool __1,ref Task __result){
  if(__1||!TestGuard.Protect(__0))return true;
  __result=Task.CompletedTask;return false;
 }
}


static class Art {
 static readonly Dictionary<(string,int,int),Godot.Texture2D> tiles=new();
 static readonly Dictionary<string,Godot.Image> sheets=new();
 public static Godot.Texture2D Get(string sheet,int index,int size){
  if(tiles.TryGetValue((sheet,index,size),out var texture))return texture;
  if(!sheets.TryGetValue(sheet,out var atlas)){
   string file=Entry.FileAt(sheet+".png");if(!File.Exists(file))return null;
   atlas=new Godot.Image();
   if(atlas.LoadPngFromBuffer(File.ReadAllBytes(file))!=Godot.Error.Ok)return null;
   sheets[sheet]=atlas;
  }
  const int rows=4;
  const int cols=4;
  int x=index%cols,y=index/cols;
  int x0=x*atlas.GetWidth()/cols,y0=y*atlas.GetHeight()/rows;
  using var icon=atlas.GetRegion(new Godot.Rect2I(x0,y0,(x+1)*atlas.GetWidth()/cols-x0,(y+1)*atlas.GetHeight()/rows-y0));
  icon.Resize(size,size,Godot.Image.Interpolation.Lanczos);
  return tiles[(sheet,index,size)]=Godot.ImageTexture.CreateFromImage(icon);
 }
 public static int Slot(object obj)=>obj switch {
  BugSpray=>12,SignalDevice=>13,MeatBook=>14,GearCare=>15,SwarmCore=>0,DeepClean=>1,HuntersLegacy=>2,RoachSkin=>3,BurrowShell=>4,LootPouch=>5,SwarmSigil=>6,DormantCore=>7,GlimmerCocoon=>8,KillerInstinct=>9,HardShell=>10,ShellGuardPower=>10,BugslayerExpert=>11,_=>-1};
}
[HarmonyPatch]
static class CustomArt {
 static IEnumerable<System.Reflection.MethodBase> TargetMethods(){
  foreach(var (t,props) in new (Type,string)[]{
   (typeof(RelicModel),"Icon IconOutline BigIcon"),
   (typeof(PotionModel),"Image LargeImage Outline"),
   (typeof(PowerModel),"Icon BigIcon"),
   (typeof(AncientEventModel),"MapIcon MapIconOutline RunHistoryIcon RunHistoryIconOutline")})
   foreach(var prop in props.Split(' '))yield return AccessTools.PropertyGetter(t,prop);
 }
 [HarmonyPriority(Priority.First)]
 static bool Prefix(object __instance,System.Reflection.MethodBase __originalMethod,ref Godot.Texture2D __result){
  int slot=Art.Slot(__instance);if(slot<0)return true;
  var name=__originalMethod.Name;
  int size=name is "get_BigIcon" or "get_LargeImage"?256:name.StartsWith("get_MapIcon")?144:96;
  var tile=Art.Get("icons",slot,size);
  if(tile==null)return true;
  __result=tile;return false;
 }
}

[HarmonyPatch(typeof(NEventOptionButton),"_Ready")]
static class ShilaButtons {
 [HarmonyPriority(Priority.Last)]
 static void Postfix(NEventOptionButton __instance){
  if(__instance.Event is not BugslayerExpert)return;
  Godot.Callable.From(()=>{if(Godot.GodotObject.IsInstanceValid(__instance)&&__instance.IsInsideTree())Bind(__instance);}).CallDeferred();
 }
 public static string Bind(NEventOptionButton node){
  if(node.Event is not BugslayerExpert||node.Option==null)return "other";
  var relic=node.Option.Relic;
  int slot=Art.Slot(relic);
  if(slot<0)return "unmapped:"+node.Option.TextKey;
  var icon=node.GetNodeOrNull<Godot.TextureRect>("%RelicIcon");
  if(icon==null)return "missing-node:"+relic.Id.Entry;
  var tex=Art.Get("icons",slot,96);
  if(tex==null)return "missing-atlas:"+relic.Id.Entry;
  if(icon.Texture!=tex)icon.Texture=tex;
  icon.Visible=true;
  var outline=icon.GetNodeOrNull<Godot.TextureRect>("%Outline");
  if(outline!=null&&outline.Texture!=tex)outline.Texture=tex;
  return relic.Id.Entry+"#"+slot+" visible="+icon.IsVisibleInTree();
 }
}
[HarmonyPatch(typeof(MegaCrit.Sts2.Core.Nodes.Relics.NRelic),"Reload")]
static class ShilaRelicView {
 [HarmonyPriority(Priority.Last)]
 static void Postfix(MegaCrit.Sts2.Core.Nodes.Relics.NRelic __instance,RelicModel ____model){
  if(!__instance.IsNodeReady()||__instance.Icon==null)return;
  if(____model==null)return;int slot=Art.Slot(____model);if(slot<0)return;
  var tex=Art.Get("icons",slot,__instance.Outline?.Visible==false?256:96);
  if(tex==null)return;
  __instance.Icon.Texture=tex;
  if(__instance.Outline!=null&&__instance.Outline.Visible)__instance.Outline.Texture=tex;
 }
}

// Resize the icon rectangle once. Native hover tweens still own Scale.
[HarmonyPatch(typeof(NAncientMapPoint),"_Ready")]
static class ShilaMapSize {
 internal static float Enlarged(float initial)=>initial*1.25f;
 static void Postfix(NAncientMapPoint __instance,IRunState ____runState){
  if(____runState?.Act?.Ancient is not BugslayerExpert)return;
  var icon=__instance.GetNodeOrNull<Godot.TextureRect>("Icon");
  if(icon==null)return;
  Godot.Callable.From(()=>{
   if(!Godot.GodotObject.IsInstanceValid(icon)||!icon.IsInsideTree()||icon.HasMeta("shila_enlarged"))return;
   var old=icon.Size;
   if(old.X<=0||old.Y<=0)return;
   var pos=icon.Position;
   var size=new Godot.Vector2(Enlarged(old.X),Enlarged(old.Y));
   var outline=icon.GetNodeOrNull<Godot.TextureRect>("Outline");
   var ext=outline==null?Godot.Vector2.Zero:outline.Size-old;
   icon.SetMeta("shila_enlarged",true);
   icon.Size=size;
   icon.Position=pos-(icon.Size-old)*.5f;
   icon.PivotOffset=icon.Size*.5f;
   if(outline!=null){outline.Size=icon.Size+ext;outline.Position=-ext*.5f;}
   Godot.GD.Print("[BugslayerLegacy] Shila map "+old+" -> "+icon.Size);
  }).CallDeferred();
 }
}

// Single-player map utility. Grant through game commands, without fabricating ancient choices.
static class RelicLab {
 internal static readonly bool Installed=File.Exists(Entry.FileAt("relic-lab.flag"));
 internal static bool Busy;
 internal static readonly string[] Names={"虫群核心","高级消杀","杀虫剂","呼救装置","虫肉处理指南","杀手传承","武器处理","地下甲壳","蟑螂皮囊","赃物袋","千足之节","蜂群印记","微光之茧","猎杀本能","安父之息"};
 internal static readonly string[] Tips={"回合开始获得1能量并加入1张黏液，洗牌再加入2张","移除1张，再选择2张升级。无法撤销","打击获得锋利2，基础打击群攻并消耗","加入2张呼救。消耗，3费，25生命，在场时再呼救回满生命并再攻击一次","生命上限增加10点。普通虫战回复10点生命，强敌和精英分别增加5和8点生命上限","地图标记、虫战减益及掉落","压扁+、消杀+，选择3张攻击牌获得锋利2","前三回合保留格挡，受伤加2张眩晕","首个超过9点的敌方伤害限制为9","接下来2场胜利各得25金币","一次性免死，沉眠时只能打出技能牌，醒来恢复50%","每次受到未格挡攻击，攻击者本场战斗失去1点力量","每战随机为1张可附魔的牌附加重放","每出10张牌，本场力量和敏捷各+1","药水。16格挡，仅第1回合完全格挡后眩晕，首领房除外"};
 internal static RelicModel Model(int i)=>i switch{
  0=>ModelDb.Relic<SwarmCore>(),1=>ModelDb.Relic<DeepClean>(),2=>ModelDb.Relic<BugSpray>(),3=>ModelDb.Relic<SignalDevice>(),
  4=>ModelDb.Relic<MeatBook>(),5=>ModelDb.Relic<HuntersLegacy>(),6=>ModelDb.Relic<GearCare>(),7=>ModelDb.Relic<BurrowShell>(),
  8=>ModelDb.Relic<RoachSkin>(),9=>ModelDb.Relic<LootPouch>(),10=>ModelDb.Relic<DormantCore>(),11=>ModelDb.Relic<SwarmSigil>(),
  12=>ModelDb.Relic<GlimmerCocoon>(),13=>ModelDb.Relic<KillerInstinct>(),_=>null};
 internal static int Hurt(int hp)=>Math.Max(1,hp-20);
 static bool Ready(NMapScreen map,RunState run)=>Installed&&!Busy&&run!=null&&ReferenceEquals(TestGuard.Solo(),run)&&map.IsOpen&&map.IsTravelEnabled&&!map.IsTraveling&&!CombatManager.Instance.IsInProgress;
 internal static void Show(NMapScreen map){
  if(!Installed)return;
  var panel=map.GetNodeOrNull<Godot.Panel>("ShilaLabPanel");
  if(panel!=null)panel.Visible=false;
  var open=map.GetNodeOrNull<Godot.Button>("ShilaLabOpen");
  if(open!=null){open.Visible=TestGuard.Solo()!=null;return;}
  if(TestGuard.Solo()==null)return;
  var font=new Godot.SystemFont{FontNames=new[]{"Microsoft YaHei","SimHei","Noto Sans CJK SC"}};
  Godot.Button Button(Godot.Control parent,string text,int x,int y,int width){
   var b=new Godot.Button{Text=text,Position=new Godot.Vector2(x,y),Size=new Godot.Vector2(width,54),ZIndex=1};
   b.AddThemeFontOverride("font",font);b.AddThemeFontSizeOverride("font_size",22);parent.AddChild(b);return b;
  }
  open=Button(map,"遗物测试",38,145,245);open.Name="ShilaLabOpen";open.ZIndex=55;
  panel=new Godot.Panel{Name="ShilaLabPanel",Size=new Godot.Vector2(850,596),ZIndex=80,Visible=false,MouseFilter=Godot.Control.MouseFilterEnum.Stop};
  panel.AddThemeStyleboxOverride("panel",new Godot.StyleBoxFlat{BgColor=new Godot.Color("171924fc")});map.AddChild(panel);
  Godot.Label Label(string text,int y,int size,string color){
   var l=new Godot.Label{Text=text,Position=new Godot.Vector2(28,y)};
   l.AddThemeFontOverride("font",font);l.AddThemeFontSizeOverride("font_size",size);l.AddThemeColorOverride("font_color",new Godot.Color(color));panel.AddChild(l);return l;
  }
  Label("希拉   /   遗物测试",18,30,"ffda78");
  Label("单人测试局 · 直接改变本局，无法撤销。悬停看效果，点选后再领取。",68,20,"c0d2de");
  var info=Label("",453,20,"ffdf98");
  var hp=Label("",548,19,"c1d9d4");
  var list=new List<Godot.Button>();int selected=-1;
  var confirm=Button(panel,"领取所选",575,489,246);
  void Refresh(){
   var run=TestGuard.Solo();if(run==null){panel.Visible=false;return;}
   var p=run.Players[0];
   hp.Text=$"生命 {p.Creature.CurrentHp}/{p.Creature.MaxHp}    牌组 {p.Deck.Cards.Count}    遗物 {p.Relics.Count}    金币 {p.Gold}";
   for(int j=0;j<list.Count;j++){
    bool owned=j<14&&p.Relics.Any(r=>r.Id==Model(j).Id);
    list[j].Disabled=owned||Busy||(j==14&&!p.HasOpenPotionSlots);
    list[j].Text=Names[j]+(owned?" · 已有":j==14&&!p.HasOpenPotionSlots?" · 已满":"");
    list[j].Modulate=j==selected?new Godot.Color("ffdb83"):Godot.Colors.White;
   }
   confirm.Disabled=selected<0||list[selected].Disabled;
  }
  for(int j=0;j<15;j++){
   int k=j;var b=Button(panel,Names[k],26+(k%3)*268,111+(k/3)*66,258);
   b.TooltipText=Tips[k];list.Add(b);
   b.Icon=Art.Get("icons",k==14?10:Art.Slot(Model(k)),42);
   b.Pressed+=()=>{if(Busy)return;selected=k;info.Text=Tips[k];Refresh();};
  }
  Button(panel,"关闭",706,14,115).Pressed+=()=>{if(!Busy)panel.Visible=false;};
  void Fit(){
   var size=map.GetViewportRect().Size;float scale=Math.Min(1f,Math.Min(size.X/930f,size.Y/670f));
   panel.Scale=Godot.Vector2.One*scale;panel.Position=(size-panel.Size*scale)*.5f;
  }
  map.Resized+=Fit;
  open.Pressed+=()=>{
   if(panel.Visible){panel.Visible=false;return;}
   var run=TestGuard.Solo();if(!Ready(map,run))return;
   selected=-1;info.Text="请选择遗物或药水，也可在下方单独测试回血。";Refresh();Fit();panel.Visible=true;
  };
  async void Do(int k){
   var run=TestGuard.Solo();if(!Ready(map,run)||k<0)return;
   var p=run.Players[0];var c=p.Creature;var before=c.CurrentHp;
   if(k<14&&p.Relics.Any(r=>r.Id==Model(k).Id))return;
   if(k==14&&!p.HasOpenPotionSlots)return;
   Busy=true;bool close=k==1;
   try{
    Refresh();info.Text="正在结算…";
    if(close){panel.Visible=false;map.Close(false);}
    string result;
    if(k==15){
     await CreatureCmd.SetCurrentHp(c,Hurt(before));result=$"模拟受伤  {before} → {c.CurrentHp}，最低保留1点生命。";
    }else if(k==16){
     await BugslayerExpert.Probe(p);result=$"先古回血  {before} → {c.CurrentHp} / {c.MaxHp}，实际恢复 {c.CurrentHp-before} 点。";
    }else if(k==14){
     var got=await PotionCmd.TryToProcure<HardShell>(p);result=got.success?"已获得安父之息。":"未获得药水："+got.failureReason;
    }else{
     await RelicCmd.Obtain(Model(k).ToMutable(),p,-1);
     result=p.Relics.Any(r=>r.Id==Model(k).Id)?"已领取「"+Names[k]+"」。关闭面板后进入下一场战斗。":"未在遗物栏找到「"+Names[k]+"」。";
    }
    Godot.GD.Print("[BugslayerLegacy] lab "+result);
    if(Godot.GodotObject.IsInstanceValid(info))info.Text=result;
   }catch(Exception e){Godot.GD.PushError("[BugslayerLegacy] lab "+e);if(Godot.GodotObject.IsInstanceValid(info))info.Text="结算失败，请查看 godot.log。";}
   finally{
    Busy=false;selected=-1;
    if(Godot.GodotObject.IsInstanceValid(map)&&map.IsInsideTree()&&ReferenceEquals(TestGuard.Solo(),run)){
     if(close&&!map.IsOpen)map.Open(false);
     if(Godot.GodotObject.IsInstanceValid(panel)){Refresh();if(close)panel.Visible=true;}
    }
   }
  }
  Button(panel,"模拟受伤 −20",26,489,248).Pressed+=()=>Do(15);
  Button(panel,"测试先古回血",294,489,248).Pressed+=()=>Do(16);
  confirm.Pressed+=()=>Do(selected);
 }
}

