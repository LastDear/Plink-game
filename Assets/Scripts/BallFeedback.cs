using UnityEngine;

namespace Plink
{
    public sealed class BallFeedback : MonoBehaviour
    {
        private PlinkGame game;
        private float lastContact = -1f;

        public void Bind(PlinkGame owner) => game = owner;

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (game == null || collision.contactCount == 0 ||
                collision.relativeVelocity.sqrMagnitude < 2f || Time.time < lastContact + 0.085f)
                return;

            lastContact = Time.time;
            game.PegHit(collision.GetContact(0).point);
        }
    }
}
