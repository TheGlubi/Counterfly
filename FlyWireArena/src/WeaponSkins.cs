using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
namespace FlyWireArena {
// Low-poly Counter-Strike 2 weapon models (data/weapons/weapons.mesh, baked by import_weapons.py, CC-BY-4.0, see NOTICE.txt).
// Every mesh points along +x, z up, pivoted at the grip, so the arena only has to turn it to the target's pitch.
internal static class WeaponSkins {
    static Dictionary<string,Mesh> all;
    static readonly string[] teamZero={"ak47","galil_ar","g3sg1","negev","bizon","mp7"};
    static readonly string[] teamOne={"m4a1s","aug","awp","mp5sd","mp9","m249"};
    public static readonly Dictionary<string,string> Titles=new Dictionary<string,string>{
        {"ak47","AK-47"},{"m4a1s","M4A1-S"},{"galil_ar","Galil AR"},{"aug","AUG"},{"awp","AWP"},{"g3sg1","G3SG1"},{"m249","M249"},
        {"negev","Negev"},{"mp5sd","MP5-SD"},{"mp7","MP7"},{"mp9","MP9"},{"bizon","PP-Bizon"},{"cz75a","CZ75-Auto"},
        {"deagle","Desert Eagle"},{"dual_elite","Dual Berettas"}};
    static void Load(){
        all=new Dictionary<string,Mesh>();
        string path=Files.PathOf("data/weapons/weapons.mesh");
        if(!File.Exists(path))return; // no skins installed: the procedural weapons stay
        try{
            using(var r=new BinaryReader(File.OpenRead(path))){
                if(Encoding.ASCII.GetString(r.ReadBytes(4))!="CFW1")return;
                int count=r.ReadInt32();
                for(int i=0;i<count;i++){
                    string name=Encoding.ASCII.GetString(r.ReadBytes(24)).TrimEnd('\0');
                    int faces=r.ReadInt32();var mesh=new Mesh();
                    for(int j=0;j<faces;j++){
                        var a=new V3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());var b=new V3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                        var c=new V3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());mesh.Tri(a,b,c,r.ReadInt32()&0xffffff);
                    }
                    all[name]=mesh;
                }
            }
        }catch(IOException){all=new Dictionary<string,Mesh>();}
    }
    public static Mesh Get(string name){if(all==null)Load();Mesh m;return name!=null&&all.TryGetValue(name,out m)?m:null;}
    // Which skin a fly carries: pistols by gear, rifles by team and round so the teams do not all hold the same gun.
    public static string For(int fly,bool counter,int gear,int round,bool heavy){
        if(heavy)return null; // RPG keeps its own model
        if(!counter)return "ak47";
        if(gear==0)return fly%2==0?"cz75a":"dual_elite";
        if(gear==1)return "deagle";
        var pool=fly/5==0?teamZero:teamOne;return pool[(fly%5+Math.Max(0,round))%pool.Length];
    }
}
}
