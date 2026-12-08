using UnityEngine;

namespace PuzzleApple.V5
{
    // Both wall faces share one charge reading and the same square opening as the rail room.
    internal sealed class ChargeDoorAppearance
    {
        readonly ChargeDoor style;
        readonly Material stripMaterial;
        readonly MaterialPropertyBlock properties=new MaterialPropertyBlock();
        readonly Transform[][] fills={new Transform[3],new Transform[3]};
        readonly Transform[][] grooves={new Transform[3],new Transform[3]};
        readonly BoxCollider[] pockets=new BoxCollider[3];
        readonly Light[] spill=new Light[2];
        readonly float localOutput;
        readonly ChargeDoor.RetractingSlab visibleSlab;
        readonly float[] lastHints={-1,-1,-1};
        float lastCharge=-1,lastGap=-1,lastLevel=-1,lastWarmth=-1,lastDiffuseFill=-1;
        bool lastWarning;
        readonly Vector3 closedPosition;
        public Renderer Slab {get;}
        public float Warmth {get;private set;}
        public ChargeDoorAppearance(Transform root,PassageJourney journey,string slabName,float localOutput,Material slabMaterial=null,ChargeDoorParts parts=null)
        {
            style=journey.EndingDoor;
            this.localOutput=localOutput;
            float width=style.width,height=style.height,border=style.PocketBorder;
            if(parts)Slab=parts.slab;
            else
            {
                var body=GameObject.CreatePrimitive(PrimitiveType.Cube);
                body.name=slabName;
                body.layer=29;
                body.transform.SetParent(root,false);
                body.transform.localPosition=Vector3.up*(height*.5f);
                body.transform.localScale=new Vector3(width,height,ChargeDoor.LeafDepth);
                Slab=body.GetComponent<Renderer>();
                Slab.sharedMaterial=slabMaterial ? slabMaterial : journey.roomMaterial;
            }
            closedPosition=Slab.transform.localPosition;
            visibleSlab=new ChargeDoor.RetractingSlab(Slab);
            for(int i=0;i<pockets.Length;i++){
                if(parts){pockets[i]=parts.pockets[i];continue;}
                bool top=i==2;
                var pocket=new GameObject(top?"Pocket head":"Pocket jamb",typeof(BoxCollider));
                pocket.layer=29;
                pocket.transform.SetParent(root,false);
                pocket.transform.localPosition=top?Vector3.up*(height+border*.5f):
                    new Vector3((2*i-1)*(width+border)*.5f,height*.5f,0);
                pocket.transform.localScale=top?new Vector3(width+2*border,border,PassageJourney.RoomWallThickness):
                    new Vector3(border,height,PassageJourney.RoomWallThickness);
                pockets[i]=pocket.GetComponent<BoxCollider>();
            }
            stripMaterial=new Material(journey.lampMaterial);
            var template=parts ? null : Resources.Load<ChargeDoorFace>("V5/ChargeDoorFace");
            for(int side=0;side<2;side++){
                var face=parts ? parts.faces[side] : Object.Instantiate(template,root,false);
                face.name="Charge door face";
                if(!parts && side==1)face.transform.localRotation=Quaternion.Euler(0,180,0);
                face.Bind(journey.blackSurround,stripMaterial,height,journey.LightStyle.LampRange(localOutput));
                for(int i=0;i<3;i++){
                    grooves[side][i]=face.grooves[i].transform;
                    fills[side][i]=face.fills[i].transform;
                }
                spill[side]=face.spill;
            }
        }
        public void Draw(float charge,float glow,float boost,bool warm,bool warning=false,float[] hints=null,float diffuseFill=0)
        {
            Warmth=Mathf.MoveTowards(Warmth,warm?1:0,ObservationTime.DeltaTime/style.colorFadeSeconds);
            if(Warmth!=lastWarmth || warning!=lastWarning){
                var tint=Color.Lerp(Color.white,style.fullWarmColor,Warmth);
                stripMaterial.SetColor("_BaseColor",tint);
                stripMaterial.SetColor("_EmissionColor",tint*(warning?1.6f:1.2f));
                lastWarmth=Warmth;
                lastWarning=warning;
            }
            float level=style.doorEmission*glow*(1+.25f*(boost-1));
            if(level!=lastLevel || diffuseFill!=lastDiffuseFill){
                properties.Clear();
                properties.SetFloat("_EdgeWidth",0);
                properties.SetFloat("_ChargeDoorEmission",level);
                properties.SetFloat("_DoorDiffuseFill",diffuseFill);
                Slab.SetPropertyBlock(properties);
                lastLevel=level;
                lastDiffuseFill=diffuseFill;
            }
            foreach(var light in spill)light.intensity=localOutput*glow;
            if(charge!=lastCharge || style.railGap!=lastGap){
                for(int side=0;side<2;side++)style.DrawChargeTrack(fills[side],grooves[side],style.width,style.height,charge);
                lastCharge=charge;
                lastGap=style.railGap;
            }
            if(hints==null)return;
            for(int i=0;i<hints.Length;i++){
                if(hints[i]==lastHints[i])continue;
                properties.Clear();
                properties.SetColor("_BaseColor",Color.Lerp(Color.black,Color.white,hints[i]*.35f));
                grooves[0][i].GetComponent<Renderer>().SetPropertyBlock(properties);
                grooves[1][2-i].GetComponent<Renderer>().SetPropertyBlock(properties);
                lastHints[i]=hints[i];
            }
        }
        public void ShowSpill(bool visible){foreach(var light in spill)light.enabled=visible;}
        public bool Owns(Collider hit)=>hit && (hit.transform==Slab.transform || System.Array.IndexOf(pockets,hit as BoxCollider)>=0);
        public void SetRise(float rise)
        {
            Slab.transform.localPosition=closedPosition+Vector3.up*rise;
            visibleSlab.SetRise(rise);
        }
        public void Dispose(){visibleSlab.Dispose();Object.Destroy(stripMaterial);}
    }
}
