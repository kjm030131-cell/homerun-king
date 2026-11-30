// RigLook.cs — 씬에 놓인 선수에 실행 시 역할·유니폼 적용 (팀 색은 구단 데이터에서)
using UnityEngine;

namespace HomerunKing.View
{
    public class RigLook : MonoBehaviour
    {
        public Role role; public string side = "home"; public int club = -1;
        void Start()
        {
            var rig = GetComponent<PlayerRig>(); if (rig == null) return;
            rig.SetRole(role);
            int c = club >= 0 ? club : side == "away" ? 1 : 0;
            var cl = Sim.Clubs.clubOf(c);
            Color c1 = PlayerRig.Hex(cl.c1), c2 = PlayerRig.Hex(cl.c2);
            rig.SetUniform(side == "ump" ? PlayerRig.Ump : side == "away" ? PlayerRig.Away(c1, c2) : PlayerRig.Home(c1));
        }
    }
}
