using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Solvers
{
    public enum AIActionType { Shoot, Pass, Mark }

    public class UtilityAISelector
    {
        public AIActionType SelectBestAction(Vector2D aiPos, Vector2D ballPos, Vector2D opponentGoal, Vector2D teammatePos, float aggression)
        {
            float distToBall = Vector2D.Distance(aiPos, ballPos);
            float distToGoal = Vector2D.Distance(aiPos, opponentGoal);

            float shootScore = (distToBall < 1.8f ? 1.0f : 0.1f) * (10f / (distToGoal + 1f)) * (0.5f + aggression);
            float passScore = (distToBall < 1.8f ? 0.85f : 0.05f) * (Vector2D.Distance(teammatePos, opponentGoal) < distToGoal ? 1.2f : 0.4f);
            float markScore = distToBall >= 1.8f ? 0.9f : 0.2f;

            if (shootScore >= passScore && shootScore >= markScore) return AIActionType.Shoot;
            if (passScore >= markScore) return AIActionType.Pass;
            return AIActionType.Mark;
        }
    }
}
