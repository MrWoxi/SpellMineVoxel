$ErrorActionPreference='Stop'
$root='Assets/Scripts'
$veins=(Get-Content "$root/Voxel/World/OreGenerator.cs" -Raw)
$veins=$veins.Substring($veins.IndexOf('internal sealed class OreVeins'))
$types=(Get-Content "$root/Voxel/Blocks/BlockType.cs" -Raw).Split('}')[0].Replace('using UnityEngine;', '')+'}'
$code="using static WorldGenerationMath;`n"+(Get-Content "$root/ThirdParty/FastNoiseLite/FastNoiseLite.cs" -Raw)+"`n"+(Get-Content "$root/Voxel/World/WorldGenerationMath.cs" -Raw)+"`n"+$types+$veins
# Homogeneous stone sample. Ignore surface, voids, floor boundaries and player targeting.
Add-Type -TypeDefinition ($code+@'
struct Vector3Int { public int x,y,z; public Vector3Int(int a,int b,int c){x=a;y=b;z=c;} }
class ChunkData { public const int ChunkSize=32; }
class VoxelIndex { public static int GetIndex(int x,int y,int z)=>x+32*(y+32*z); }
class CaveGenerator { public int floor; public int FloorAt(float y)=>floor; }
class Ore {
 public BlockType BlockType; public int Chance,SellSize,FirstCaveFloor,MinRadius,MaxRadius;
 public float PlotnostiOre,Frequency,Amplitude; public FastNoiseLite.NoiseType NoiseType;
 public Ore NoiseSettings=>this;
}
public class SampleOre {
 static System.Collections.Generic.List<Ore> ores=new();
 public static void Add(int t,int c,int s,int f,int a,int b,float d,int n,float freq,float amp){
 ores.Add(new Ore{BlockType=(BlockType)t,Chance=c,SellSize=s,FirstCaveFloor=f,MinRadius=a,MaxRadius=b,PlotnostiOre=d,NoiseType=(FastNoiseLite.NoiseType)n,Frequency=freq,Amplitude=amp});}
 public static void Check(int[,] cost,bool radius,int scale){
 int bought=0;var pass=new int[5];var sizes=new[]{128,384,1024,2048,4096};
 for(int seed=1;seed<=32;seed++){
  var inventory=new int[20];var blocks=new BlockType[32768];
  for(int f=1;f<=5;f++){
   for(int i=0;i<sizes[f-1]*scale;i++){
    if(i%512==0){
     Array.Fill(blocks,BlockType.Stone);
     foreach(var o in ores)new OreVeins(o,seed).FillChunk(blocks,new Vector3Int(i/512*32,-96*f,0),new CaveGenerator{floor=f});
    }
    int p=(i*173+seed)%512;
    int start=4*((p%8)+32*(p/8%8)+1024*(p/64));
    for(int j=0;j<64;j++)inventory[(int)blocks[start+j%4+32*(j/4%4)+1024*(j/16)]]++;
   }
   for(int j=0;j<20;j++)inventory[j]-=cost[f-1,j];
   // First radius rank costs 20 coal and 40 coins (20 copper).
   if(radius && f==1 && inventory[8]>=20 && inventory[9]>=20){
    inventory[8]-=20; inventory[9]-=20; bought++;
   }
   if(Array.TrueForAll(inventory,x=>x>=0))pass[f-1]++;
  }
 }
 if(radius) Console.WriteLine("Bought Radius I on floor one: "+bought);
 Console.WriteLine("Cumulative affordability at each floor out of 32: "+string.Join(" ",pass));
 }
 public static string Run(int floor){
 ores.Sort((a,b)=>a.Chance!=b.Chance?a.Chance.CompareTo(b.Chance):a.BlockType.CompareTo(b.BlockType));
 var counts=new int[20]; var blocks=new BlockType[32768];
 for(int seed=1;seed<=32;seed++){
 Array.Fill(blocks,BlockType.Stone);
 foreach(var o in ores)new OreVeins(o,seed).FillChunk(blocks,new Vector3Int(0,-96*floor,0),new CaveGenerator{floor=floor});
 foreach(var b in blocks)counts[(int)b]++;
 }
 return floor+" "+string.Join(" ",Array.ConvertAll(counts[8..],x=>Math.Round(x*10000.0/1048576,1)));
 }
}
'@)
foreach($file in Get-ChildItem Assets/Game/Ore/*.asset){
 $p=@{}
 foreach($line in Get-Content $file){if($line -match '^\s+(\w+): ([\d.]+)$'){$p[$Matches[1]]=$Matches[2]}}
 [SampleOre]::Add($p.BlockType,$p.Chance,$p.SellSize,$p.FirstCaveFloor,$p.MinRadius,$p.MaxRadius,$p.PlotnostiOre,$p.NoiseType,$p.Frequency,$p.Amplitude)
}
'Floor Coal Copper Tin Iron Silver Gold Mithril Orichalcum Adamantine Chlorophyte Demonite Luminite per 10000'
1..5 | ForEach-Object {[SampleOre]::Run($_)}

$cost=[int[,]]::new(5,20)
$i=0
$source=Get-Content "$root/Player/Player/PlayerStats.Destruction.cs" -Raw
foreach($recipe in [regex]::Matches($source,'new MiningRecipe\(([^;]+?)\),\s*(?=new MiningRecipe|\})')){
 foreach($m in [regex]::Matches($recipe.Value,'MiningIngredient\((\w+), (\d+)\)')){
  $t=[int][BlockType]::($m.Groups[1].Value)
  $cost[[int][math]::Floor($i/2),$t]+=[int]$m.Groups[2].Value
 }
 $i++
}
if($i -ne 9){throw 'Expected nine recipes'}
[SampleOre]::Check($cost,$false,1)
[SampleOre]::Check($cost,$true,1)
"Double volume (983040 blocks)"
[SampleOre]::Check($cost,$true,2)
