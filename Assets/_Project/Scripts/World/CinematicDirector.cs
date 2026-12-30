using Joak.Core;
using Joak.Player;
using UnityEngine;

namespace Joak.World
{
    /// <summary>Açılış ve bitiş sinematikleri; sinematik sürerken oyuncu girişi kapalıdır.</summary>
    public sealed class CinematicDirector : MonoBehaviour
    {
        private MissionDirector director;
        private TPSCameraController view;
        private bool intro;
        private bool finished;

        private void Update()
        {
            MissionPopulator world = MissionPopulator.Instance;
            if (director == null) director = MissionDirector.Instance;
            if (view == null && Camera.main != null) view = Camera.main.GetComponent<TPSCameraController>();
            if (director == null || view == null || world == null || world.Player == null) return;

            bool wantsIntro = director.Phase == MissionPhase.AmbushIntro;
            if (wantsIntro != intro)
            {
                intro = wantsIntro;
                world.Player.GetComponent<TacticalInput>().enabled = !intro;
                if (intro) view.PlayOrbit(world.PatrolVan, 15f, 6.5f, 7f, 600f);
                else
                {
                    view.StopCinematic();
                    view.SetTarget(world.Player.transform);
                }
            }

            if (director.Phase == MissionPhase.Complete && !finished)
            {
                finished = true;
                view.PlayOrbit(world.PatrolVan, 24f, 11f, 6f, 600f);
            }
        }
    }
}
