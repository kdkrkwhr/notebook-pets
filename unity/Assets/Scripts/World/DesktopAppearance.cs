using UnityEngine;
using UnityEngine.Rendering;

namespace NoteBuddy.UnityGame
{
    internal static class DesktopAppearance
    {
        // Personal display preferences, scoped to the same profile as its language choice.
        private static string prefix;
        private static string Prefix => prefix ??= "atelier.desktop." + Hash128.Compute(GameBridge.ProfileDirectory) + ".";
        public static int Size
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(Prefix+"size",1),0,2);
            set { PlayerPrefs.SetInt(Prefix+"size",Mathf.Clamp(value,0,2)); PlayerPrefs.Save(); }
        }
        public static float Scale => Size==0 ? .76f : Size==2 ? 1.32f : 1f;
        public static bool Paper
        {
            get => PlayerPrefs.GetInt(Prefix+"paper",0)!=0;
            set { PlayerPrefs.SetInt(Prefix+"paper",value ? 1 : 0); PlayerPrefs.Save(); }
        }
    }

    public sealed partial class HideoutWorld
    {
        private GameObject paperBacking;
        private Mesh desktopPaperMesh;
        private Material desktopPaperPaint;
        internal float DesktopScale => desktopPetScale;

        private void UpdateDesktopPaper()
        {
            if (!desktopPaper) return;
            if (!paperBacking)
            {
                const int count=48;
                var points=new Vector3[count+1];
                var colors=new Color32[count+1];
                var triangles=new int[count*3];
                colors[0]=new Color(1f,.97f,.84f,.94f);
                for(int i=0;i<count;i++)
                {
                    float t=i*2*Mathf.PI/count;
                    points[i+1]=new Vector3(Mathf.Cos(t)*.76f,Mathf.Sin(t)*.92f,0);
                    colors[i+1]=new Color(.9f,.85f,.67f,.79f);
                    triangles[i*3]=0; triangles[i*3+1]=1+(i+1)%count; triangles[i*3+2]=i+1;
                }
                desktopPaperMesh=new Mesh {name="Desktop paper oval",vertices=points,triangles=triangles,colors32=colors};
                desktopPaperMesh.RecalculateNormals(); desktopPaperMesh.RecalculateBounds();
                desktopPaperPaint=Scenery.Paint();
                Scenery.Transparent(desktopPaperPaint);
                desktopPaperPaint.renderQueue=(int)RenderQueue.Transparent-30;
                paperBacking=new GameObject("Desktop paper");
                paperBacking.transform.SetParent(transform,false);
                paperBacking.AddComponent<MeshFilter>().sharedMesh=desktopPaperMesh;
                var renderer=paperBacking.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=desktopPaperPaint;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;
            }
            paperBacking.SetActive(true);
            float height=Mathf.Max(1f,pet.BodyHeight);
            paperBacking.transform.SetPositionAndRotation(pet.transform.position + view.transform.up*(height*.54f)+view.transform.forward*2.5f,
                view.transform.rotation);
            paperBacking.transform.localScale=Vector3.one*(height*.68f);
        }
    }
}
