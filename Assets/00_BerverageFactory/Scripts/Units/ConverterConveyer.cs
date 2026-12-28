using UnityEngine;

namespace FBFactory
{
    public class ConverterConveyer : Unit_ConveyerBelt
    {
        public void SetMoveDirection(Vector3 localDirection)
        {
            Vector3 previousDirection = MoveDirection;
            SetLocalMoveDirection(localDirection);
            if (FbfQaLog.IsEnabled && previousDirection != MoveDirection)
                FbfQaLog.Write("converter-direction", FbfQaLog.Identify(this), null,
                    $"from={previousDirection.ToString("R")} to={MoveDirection.ToString("R")}");
        }
    }
}
