using UnityEngine;

namespace Autonomia
{
    // A silk rosette with trailing threads. The shooter commits to its aim at release.
    sealed class SpiderWeb : MonoBehaviour
    {
        static Mesh mesh;
        static Material material;
        Vector3 velocity;
        float life = 1.3f;

        public static void Fire(Vector3 start, Vector3 target)
        {
            if (!mesh)
            {
                var b = new BoxMesh();
                Color silk = new Color(.84f,1,.96f);
                for (int i = 0; i < 8; i++)
                {
                    float angle = i*Mathf.PI/4;
                    var ray = new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
                    for (int j=1; j<=4; j++)
                    {
                        var center = ray*(.047f*j);
                        var half = new Vector3(.026f,.026f,.03f);
                        b.Add(center-half,center+half,silk,false);
                    }
                    var end = ray*.16f;
                    var strand = new Vector3(.013f,.013f,0);
                    b.Add(end-strand-Vector3.forward*.32f,end+strand,silk,false);
                }
                b.Add(-Vector3.one*.072f,Vector3.one*.072f,Color.white,false);
                mesh = b.ToMesh("Silk");
                material = BoxMesh.WhiteMaterial();
            }
            var go = new GameObject("Spider web");
            Vector3 direction = (target-start).normalized;
            go.transform.SetPositionAndRotation(start, Quaternion.LookRotation(direction));
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            go.AddComponent<SpiderWeb>().velocity = direction*11f;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame || (life -= Time.deltaTime) <= 0)
            {
                Destroy(gameObject);
                return;
            }
            var step = velocity*Time.deltaTime;
            int n = Mathf.Max(1,Mathf.CeilToInt(step.magnitude/.15f));
            var players = WorldPlayers.All();
            for (int i=0; i<n; i++)
            {
                transform.position += step/n;
                var cell = Vector3Int.FloorToInt(transform.position);
                if (!gm.World.TryGetBlock(cell.x,cell.y,cell.z,out var b) || BlockInfo.IsSolid(b))
                {
                    Destroy(gameObject);
                    return;
                }
                if (!Net.IsAuthority) continue;
                foreach (var who in players)
                {
                    Vector3 delta = transform.position-who.Feet;
                    if (who.Ignored || delta.y < 0 || delta.y > 1.85f || delta.x*delta.x+delta.z*delta.z > .23f) continue;
                    WorldPlayers.Hit(who,CombatSettings.WebDamage,transform.position-transform.forward,0f);
                    Destroy(gameObject);
                    return;
                }
            }
        }
    }
}
