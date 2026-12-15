using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HollowMall.Gore
{
    /// <summary>Marker on ripped-off body parts so the debug panel can clean them all up.</summary>
    public class GoreProp : MonoBehaviour
    {
        static readonly HashSet<GoreProp> AllProps = new();

        void OnEnable() => AllProps.Add(this);
        void OnDisable() => AllProps.Remove(this);

        public static void DestroyAll()
        {
            foreach (var prop in AllProps.ToArray())
                if (prop != null) Destroy(prop.gameObject);
            AllProps.Clear();
        }
    }
}
