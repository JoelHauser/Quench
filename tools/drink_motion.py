# The bottle through the vanilla drink clips, for tests/Harness:  python tools/drink_motion.py <SPT 5 folder> <motion.txt> [aquamari|canister]
import sys; sys.path.insert(0,"H:/SPTMods/_spt5/DynamicBackpacks/tools"); sys.path.insert(0,"H:/SPTMods/_spt5/Smoker/tools/clips")
import unity6, UnityPy, numpy as np, json, zlib, cliplib, inspect
KIND=sys.argv[3] if len(sys.argv)>3 else "water"; AQ=KIND=="aquamari"
FOLDER,NAME,BODY,CAP,MOUTH,CLIPS,SIPS={      # sips: frames of the loop, until the game ends the drink
  "water":("item_bottle","item_water_bottle","/mod_item","/cap",.1608,["item_water_bottle"+c for c in("_out_to_use","_use","_use_to_out")],58),
  "aquamari":("item_filterbottle","item_filterbottle","/fb_root","/fb_root/fb_cap",.2267,["item_filterbottle"+c for c in("_out_to_use","_use","_use_to_out")],100),
  "canister":("item_drink_purewater","item_drink_purewater","/mod_item","/cap",.158,["purewater"+c for c in("_out_to_idle","_use","_idle_to_out")],392)}[KIND]
R=""+sys.argv[1]+"/EscapeFromTarkov_Data/StreamingAssets/Windows/assets/content/weapons/usable_items/"+FOLDER+"/"
def q2m(q):
  x,y,z,w=np.array(q)/np.linalg.norm(q)
  return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
P="Weapon_root/Weapon_root_anim/weapon"
need=["Weapon_root","Weapon_root/Weapon_root_anim",P,P+BODY,P+CAP,"Camera_animated","Weapon_root/Camera_animated"]
crc={zlib.crc32(p.encode()):p for p in need}
ec=UnityPy.load(R+NAME+"_container.bundle"); T={};rest={}
for o in ec.objects:
  if o.type.name=="Transform":T[o.path_id]=o.read()
for t in T.values():
  n=[t.m_GameObject.read().m_Name];x=t
  while x.m_Father.path_id in T: x=T[x.m_Father.path_id];n.append(x.m_GameObject.read().m_Name)
  if n[-1]==NAME+".generated":
    p="/".join(reversed(n[:-1])); q=t.m_LocalRotation;v=t.m_LocalPosition; rest[p]=((v.x,v.y,v.z),(q.x,q.y,q.z,q.w))
print([p for p in rest if "amera" in p])
e=UnityPy.load(R+"client_assets.bundle")
for o in e.objects:
  if o.type.name!="AnimationClip":continue
  tr=o.read_typetree()
  if tr["m_Name"].endswith("_3rd"):continue
  print("##",tr["m_Name"]); d=cliplib.decode(tr); 

  B=tr["m_ClipBindingConstant"]["genericBindings"]; print([ (crc[b["path"]],b["attribute"]) for b in B if b["path"] in crc])
def eul(d):
  x,y,z=np.radians(d); cx,sx,cy,sy,cz,sz=np.cos(x),np.sin(x),np.cos(y),np.sin(y),np.cos(z),np.sin(z)
  return np.array([[cy,0,sy],[0,1,0],[-sy,0,cy]])@np.array([[1,0,0],[0,cx,-sx],[0,sx,cx]])@np.array([[cz,-sz,0],[sz,cz,0],[0,0,1]])
tt=0;out=[];count=[]
for name in CLIPS:
  tr=[o.read_typetree() for o in e.objects if o.type.name=="AnimationClip" and o.read().m_Name==name][0]
  times,v=cliplib.decode(tr); ch=cliplib.channels(tr,crc)
  C={(p,a):ix for p,a,ix in ch}
  def loc(p,f):
    pos,q=rest[p]; pos=np.array(pos); M=q2m(q)
    if (p,1) in C: pos=v[f,C[(p,1)]]
    if (p,2) in C: M=q2m(v[f,C[(p,2)]])
    if (p,4) in C: M=eul(v[f,C[(p,4)]])
    return M,pos
  print("\n##",name,[k for k in C if k[1]==4][:3])
  for f in range(len(times)):
    M,p=np.eye(3),np.zeros(3)
    for b in("Weapon_root","Weapon_root/Weapon_root_anim",P,P+BODY):
      m,q=loc(b,f); p=p+M@q; M=M@m
    cm,cp=loc("Camera_animated",f); ax=M[:,2]; mouth=p+M@np.array([0,0,MOUTH])
    # cap
    M2,p2=np.eye(3),np.zeros(3)
    for b in("Weapon_root","Weapon_root/Weapon_root_anim",P)+((P+BODY,) if AQ else ())+(P+CAP,):
      m,q=loc(b,f); p2=p2+M2@q; M2=M2@m
    out.append((tt+times[f],M.copy(),p.copy()))
    if f%4==0: print(f"t{tt+times[f]:.2f} tilt {np.degrees(np.arccos(np.clip(ax[1],-1,1))):5.1f} axis {ax.round(2)} mouth-cam {(mouth-cp).round(3)} |{np.linalg.norm(mouth-cp):.3f}| cap-mouth {np.linalg.norm(p2-mouth):.3f} camrot {np.degrees(np.arccos(np.clip((np.trace(cm)-1)/2,-1,1))):.1f}")
  tt+=times[-1]; count.append(len(times))
# out: time, position, the bottle's x, y and z axes; the sip loop runs until about 5 s, as a 3 s drink needs
t=np.array([o[0] for o in out]); first,loop=count[0]-1,list(range(count[0],count[0]+count[1]-1))
idx=list(range(first))+[loop[i%len(loop)] for i in range(SIPS)]+list(range(sum(count[:2]),len(t)))
with open(sys.argv[2],"w") as f:
  for i,k in enumerate(idx): f.write(" ".join(f"{x:.6f}" for x in [i/30,*out[k][2],*out[k][1][:,0],*out[k][1][:,1],*out[k][1][:,2]])+"\n")
