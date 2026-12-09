using ZombieShooter.Core.Commands;

namespace ZombieShooter.Core;

public interface IGameAccess
{
    GameSession Session { get; }

    void SetInput(int playerId, PlayerInput input);

    bool Queue(IGameCommand command);

    void Tick(float dt);

    void ClearInputs();

    SessionSnapshot Snapshot(int connectedPlayers = 0);
}