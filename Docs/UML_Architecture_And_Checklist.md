# Hồ Sơ Thiết Kế Kiến Trúc, Sơ Đồ UML, Ma Trận Kiểm Chứng & Bảng Đối Chiếu Checklist (MI4090)

Tài liệu này đồng bộ **100% hai chiều (A ↔ B)** với mã nguồn thực chạy trong dự án **2D Football Arena / Disco Soccer Unity (Nhóm 02 người: TV1 & TV2)**, đáp ứng đồng thời cả tiêu chí **Khoa học Tính toán (KHTT)** lẫn **Phát triển Trò chơi (Game Development)**.

---

## 1. Kiến Trúc Phân Tầng Package Diagram (Đồ Thị Không Chu Trình — 0 Phụ Thuộc Vòng)

Chiều phụ thuộc tuân thủ tuyệt đối đồ thị có hướng không chu trình (**DAG — 0 Circular Dependency** giữa cả các tầng lẫn các namespace nội bộ của `Core`):
- **`DiscoFootball.Core.Domain` (Hạt nhân trong cùng — `0` `using DiscoFootball.*`)**: Miền toán học, thực thể bất biến, cây ngoại lệ `GameException` (9 lớp gồm `NetworkConnectionException`), `XorShiftRng : IRng`, `IDiscStatProvider`, `ISkillStrategy`, `SkillCooldown`, `DiscBuffDecorator`, `LeagueModels`, `LanModels`.
- **`DiscoFootball.Core.Contracts` (Chỉ phụ thuộc `Core.Domain` — mỗi Interface 1 tệp riêng chuẩn ISP/SRP)**: `IPhysicsSolver`, `ICollisionEngine`, `ITacticalPlanner`, `IRoleAssigner`, `IAIBehavior`, `IMatchEventPublisher` / `IMatchEventSubscriber` / `IMatchEventBus`, `ISimulationCommand`, `ISaveStorage`, `ISimulationExporter`, `IPlayerInput`, `IAudioService`, `IVfxService`, `ILanTransport`.
- **`DiscoFootball.Core.Solvers` (Phụ thuộc `Core.Domain` + `Core.Contracts`)**:
  - **TV1**: `SemiImplicitEulerSolver` $O(h^1)$, `VelocityVerletSolver` $O(h^2)$, `RungeKutta4Solver` $O(h^4)$, `CollisionResolver` (phân tách va chạm tường `Wall` và cột dọc khung thành `GoalPost`).
  - **TV2**: `NewtonInterceptSolver`, `PotentialFieldPlanner`, `DynamicRoleAssigner : IRoleAssigner`, `UtilityAISelector`.
- **`DiscoFootball.Core.Patterns` (Phụ thuộc `Core.Domain` + `Core.Contracts` + `Core.Solvers`)**:
  - **TV1**: 4 chiến lược kỹ năng chuẩn Live OCP (`ScreamerSkill`, `AccelerationBurstSkill`, `PhenomenalPassSkill`, `MagneticShieldSkill`), `FlickDiscCommand`, `ActivateSkillCommand`, `KickBallCommand`, `PassBallCommand`, `SwapSolverCommand`.
  - **TV2**: 4 chiến lược vai trò AI (`CoreGoalkeeperAI`, `InterceptorAI`, `PlaymakerAI`, `StrikerAI`), `MatchStateMachine`, `MatchEventBus`, `MatchRulesEngine`, `MatchSnapshotService`, `LeagueSeasonManager`, `LanWireCodec`, `LanMatchCoordinator`, `EntityFactory`, `MatchSimulationRunner`, `SimulationBenchmarkSuite`.
- **`DiscoFootball.Infrastructure` (Phụ thuộc `Core.*`)**: `JsonConfigLoader`, `JsonSaveStorage : ISaveStorage` (ghi nguyên tử `.tmp`), `SimulationExporter : ISimulationExporter`, `UnityInputAdapter : IPlayerInput`, `UdpTcpLanTransport : ILanTransport` (TCP NoDelay + UDP Auto-Discovery), `AudioManager : IAudioService` (15 clips / `ObjectPool<PooledAudioChannel>` 12 kênh), `ObjectPool<T>`, `ResourceSpriteCatalog`.
- **`DiscoFootball.Presentation` (Phụ thuộc `Core.*` + `Infrastructure`)**: `GameBootstrapper` (Composition Root duy nhất — **0 lời gọi Singleton `.Instance` rải rác**), `VfxManager : IVfxService` (`ObjectPool<PooledVfx>`), `ArenaViewController`, `DiscView`, `DragFlickController`, `ScientificTelemetryChart`, `UIFlowManager` + 6 SRP Views (`DiscoMainMenuView`, `DiscoFriendlySetupView`, `DiscoLeagueView`, `DiscoVersusLanView`, `DiscoSettingsView`, `DiscoScientificLabView`).

```mermaid
flowchart TD
    subgraph Presentation["Tầng 3: DiscoFootball.Presentation (Unity Scene & UI Adapters)"]
        GB["GameBootstrapper (Composition Root)"]
        UI["UIFlowManager"]
        CHART["ScientificTelemetryChart (View 2)"]
        ARENA["ArenaViewController & DiscView & DragFlickController & VfxManager (View 1)"]
    end

    subgraph Infrastructure["Tầng 2: DiscoFootball.Infrastructure (I/O, Atomic Save, ObjectPool, Audio, Input)"]
        CFG["JsonConfigLoader & JsonSaveStorage (ISaveStorage)"]
        EXP["SimulationExporter (ISimulationExporter: CSV / PNG / JSON)"]
        ADA["UnityInputAdapter (IPlayerInput) & AudioManager (IAudioService + ObjectPool)"]
    end

    subgraph Core["Tầng 1: DiscoFootball.Core (noEngineReferences: true — 0 UnityEngine)"]
        PATTERNS["Core.Patterns (MatchSimulationRunner, MatchStateMachine, MatchRulesEngine, MatchSnapshotService, EntityFactory, 4 Skills, 4 AIBehaviors, Commands)"]
        SOLVERS["Core.Solvers (TV1: Euler, Verlet, RK4, CollisionResolver | TV2: NewtonIntercept, PotentialField, DynamicRoleAssigner, UtilityAI)"]
        CONTRACTS["Core.Contracts (IPhysicsSolver, ICollisionEngine, ITacticalPlanner, IRoleAssigner, IAIBehavior, IMatchEventBus, ISaveStorage, IPlayerInput, IAudioService, IVfxService)"]
        DOMAIN["Core.Domain (0 phụ thuộc ngoài: Vector2D, ArenaBounds, PhysicsMaterialSpec, BallEntity, PlayerDisc, BossCaptainDisc, SpeedsterDisc, DiscBuffDecorator, ISkillStrategy, IRng, XorShiftRng, GameException)"]
    end

    GB --> UI
    GB --> CHART
    GB --> ARENA
    GB --> Infrastructure
    Presentation --> PATTERNS
    Presentation --> CONTRACTS
    Infrastructure --> CONTRACTS
    Infrastructure --> DOMAIN
    PATTERNS --> SOLVERS
    PATTERNS --> CONTRACTS
    PATTERNS --> DOMAIN
    SOLVERS --> CONTRACTS
    SOLVERS --> DOMAIN
    CONTRACTS --> DOMAIN
```

---

## 2. Sơ Đồ Lớp UML Tổng Thể (≥ 32 Lớp Thực Chất & Đủ 6 Quan Hệ UML 2.x)

### Phân tích 6 quan hệ UML 2.x khớp 1–1 với mã nguồn:
1. **Realization (`..|>`)**: `RungeKutta4Solver ..|> IPhysicsSolver`, `PotentialFieldPlanner ..|> ITacticalPlanner`, `DynamicRoleAssigner ..|> IRoleAssigner`, `DiscBuffDecorator ..|> IDiscStatProvider`, `MatchEventBus ..|> IMatchEventBus`, `JsonSaveStorage ..|> ISaveStorage`.
2. **Generalization / Inheritance (`--|>`)**: `BossCaptainDisc --|> PlayerDisc`, `SpeedsterDisc --|> PlayerDisc`, `InvalidStepSizeException --|> GameException`, `StorageIOException --|> GameException`, `IMatchEventBus --|> IMatchEventPublisher`, `IMatchEventBus --|> IMatchEventSubscriber`.
3. **Composition (`*--` — khởi tạo nội bộ & gắn chặt vòng đời)**: `MatchSimulationRunner *-- MatchStateMachine` (`StateMachine = new MatchStateMachine(...)` khởi tạo trực tiếp trong Constructor), `PlayerDisc *-- SkillCooldown`.
4. **Aggregation (`o--` — truyền từ ngoài qua Constructor Injection / tồn tại độc lập)**: `MatchSimulationRunner o-- IPhysicsSolver`, `MatchSimulationRunner o-- ITacticalPlanner`, `MatchSimulationRunner o-- IRoleAssigner`, `MatchSimulationRunner o-- IMatchEventPublisher`, `DiscBuffDecorator o-- IDiscStatProvider`.
5. **Association (`-->`)**: `PlayerDisc --> ISkillStrategy`, `PotentialFieldPlanner --> UtilityAISelector`.
6. **Dependency (`..>`)**: `MatchSimulationRunner ..> SimulationTelemetryStep`, `MatchRulesEngine ..> MatchOutcome`, `MatchSnapshotService ..> SaveGameData`.

```mermaid
classDiagram
    class IPhysicsSolver {
        <<interface>>
        +string SolverName
        +int TheoreticalOrder
        +StepBall(BallEntity ball, PhysicsMaterialSpec mat, float zoneMult, float dt) void
        +StepDisc(PlayerDisc disc, PhysicsMaterialSpec mat, float zoneMult, float dt) void
    }

    class SemiImplicitEulerSolver
    class VelocityVerletSolver
    class RungeKutta4Solver {
        +EvaluateExactConstantSpinTrajectory()$ ValueTuple
    }

    class ICollisionEngine {
        <<interface>>
        +ResolveDiscBallCollision(PlayerDisc disc, BallEntity ball, float restitution) bool
        +ResolveDiscDiscCollision(PlayerDisc a, PlayerDisc b, float restitution) bool
        +ResolveBallWallCollision(BallEntity ball, ArenaBounds bounds, GoalFrame l, GoalFrame r, float e) bool
        +ResolveDiscWallCollision(PlayerDisc disc, ArenaBounds bounds, float e) void
        +ResolveBallObstacleCollision(BallEntity ball, ObstacleEntity obs) bool
    }

    class CollisionResolver

    class ITacticalPlanner {
        <<interface>>
        +string PlannerName
        +ComputePlan(PlayerDisc agent, BallEntity ball, Vector2D ownGoal, Vector2D enemyGoal, IReadOnlyList~PlayerDisc~ discs, IReadOnlyList~ObstacleEntity~ obs, float aggr) TacticalPlan
    }

    class NewtonInterceptSolver {
        -float _epsilon
        -int _maxIter
        +SolveIntercept(Vector2D agentPos, float speed, BallEntity ball) ValueTuple
        +ComputePlan(...) TacticalPlan
    }

    class PotentialFieldPlanner {
        -float _attractiveGain
        -float _obstacleRepulsiveGain
        -float _teammateSeparationGain
        +ComputePlan(...) TacticalPlan
    }

    class IRoleAssigner {
        <<interface>>
        +AssignRoles(IReadOnlyList~PlayerDisc~ discs, ISet~PlayerDisc~ humans, BallEntity ball, Vector2D leftGoal, Vector2D rightGoal) void
    }

    class DynamicRoleAssigner {
        +AssignRoles(IReadOnlyList~PlayerDisc~ discs, ISet~PlayerDisc~ humans, BallEntity ball, Vector2D leftGoal, Vector2D rightGoal) void
        +GetRoleTargetSpeed(PlayerDisc agent, DynamicTacticalRole role)$ float
    }

    class IAIBehavior {
        <<interface>>
        +string RoleName
        +AIRoleConfig Config
        +Decide(PlayerDisc self, BallEntity ball, Vector2D ownGoal, Vector2D enemyGoal, Vector2D mate) AIDecision
    }

    class CoreGoalkeeperAI
    class InterceptorAI
    class PlaymakerAI
    class StrikerAI

    class IDiscStatProvider {
        <<interface>>
        +GetMoveSpeed() float
        +GetKickMultiplier() float
        +GetShieldRadiusBonus() float
        +GetMass() float
    }

    class PlayerDisc {
        +Vector2D Position
        +Vector2D SpawnPosition
        +Vector2D Velocity
        +Vector2D DriveAcceleration
        +float BaseMoveSpeed
        +float Stamina
        +SetInitialSpawn(Vector2D spawnPos) void
        +ResetToKickoff() void
        +ApplyBuff(...) void
        +ApplyFlickImpulse(Vector2D drag, float maxDrag, float maxImpulse) Vector2D
        +TryUseSkill(float baseForce, out float finalForce) bool
        +Tick(float dt) void
    }

    class BossCaptainDisc
    class SpeedsterDisc

    class DiscBuffDecorator {
        -IDiscStatProvider _inner
        +bool IsExpired
        +Tick(float dt) void
        +Unwrap() IDiscStatProvider
    }

    class ISkillStrategy {
        <<interface>>
        +string Name
        +float StaminaCost
        +float CooldownDuration
        +CalculateKickForce(float baseForce) float
        +OnActivated(PlayerDisc owner) void
        +ApplyBallSkillEffect(PlayerDisc owner, BallEntity ball, Vector2D dir, float force) void
    }

    class ScreamerSkill
    class AccelerationBurstSkill
    class PhenomenalPassSkill
    class MagneticShieldSkill

    class MatchStateMachine {
        +MatchState CurrentState
        +int BlueScore
        +int RedScore
        +float TimeRemaining
        +Tick(float dt) void
        +ConsumeTimeWhilePaused(float dt) void
        +RegisterGoal(Team team) void
        +ResumeAfterGoal() void
        +TogglePause() void
        +RestoreState(int b, int r, float t, MatchState s) void
        -TransitionTo(MatchState next) void
    }

    class IMatchEventPublisher {
        <<interface>>
        +PublishGoalScored(Team t, int b, int r) void
        +PublishScoreRestored(int b, int r) void
        +PublishStateChanged(MatchState s) void
        +PublishSkillActivated(PlayerDisc owner, string skill) void
        +PublishTelemetry(SimulationTelemetryStep step) void
    }

    class IMatchEventSubscriber {
        <<interface>>
    }

    class IMatchEventBus {
        <<interface>>
    }

    class MatchEventBus
    class ISaveStorage {
        <<interface>>
        +SaveGame(SaveGameData data) void
        +LoadGame() SaveGameData
    }

    class MatchRulesEngine {
        +EvaluateOutcome(int blue, int red)$ MatchOutcome
        +ResetEntitiesToKickoff(MatchSimulationRunner runner, Vector2D ballStart)$ void
    }

    class MatchSnapshotService {
        +CaptureSnapshot(...)$ SaveGameData
        +RestoreSnapshotIntoRunner(...)$ void
    }

    class MatchSimulationRunner {
        -IPhysicsSolver _physicsSolver
        -ICollisionEngine _collisionEngine
        -ITacticalPlanner _tacticalPlanner
        -IRoleAssigner _roleAssigner
        +MatchStateMachine StateMachine
        +Step(float dt, bool allowWhenPaused) SimulationTelemetryStep
        +ExecuteCommand(ISimulationCommand cmd) void
    }

    IPhysicsSolver <|.. SemiImplicitEulerSolver
    IPhysicsSolver <|.. VelocityVerletSolver
    IPhysicsSolver <|.. RungeKutta4Solver
    ICollisionEngine <|.. CollisionResolver
    ITacticalPlanner <|.. NewtonInterceptSolver
    ITacticalPlanner <|.. PotentialFieldPlanner
    IRoleAssigner <|.. DynamicRoleAssigner
    IAIBehavior <|.. CoreGoalkeeperAI
    IAIBehavior <|.. InterceptorAI
    IAIBehavior <|.. PlaymakerAI
    IAIBehavior <|.. StrikerAI
    IDiscStatProvider <|.. PlayerDisc
    IDiscStatProvider <|.. DiscBuffDecorator
    PlayerDisc <|-- BossCaptainDisc
    PlayerDisc <|-- SpeedsterDisc
    ISkillStrategy <|.. ScreamerSkill
    ISkillStrategy <|.. AccelerationBurstSkill
    ISkillStrategy <|.. PhenomenalPassSkill
    ISkillStrategy <|.. MagneticShieldSkill
    IMatchEventPublisher <|-- IMatchEventBus
    IMatchEventSubscriber <|-- IMatchEventBus
    IMatchEventBus <|.. MatchEventBus

    DiscBuffDecorator o-- IDiscStatProvider
    PlayerDisc --> ISkillStrategy
    MatchSimulationRunner *-- MatchStateMachine
    MatchSimulationRunner o-- IPhysicsSolver
    MatchSimulationRunner o-- ICollisionEngine
    MatchSimulationRunner o-- ITacticalPlanner
    MatchSimulationRunner o-- IRoleAssigner
    MatchSimulationRunner o-- IMatchEventPublisher
    MatchSimulationRunner o-- IAIBehavior
    MatchSimulationRunner ..> MatchRulesEngine
    MatchSnapshotService ..> MatchSimulationRunner
```

---

## 3. Bốn Sơ Đồ Hành Vi Động (≥ 4 Sơ Đồ Xuyên Phân Hệ TV1 ↔ TV2)

### 3.1. Sequence Diagram 1 — Chu trình 1 bước mô phỏng xuyên phân hệ `MatchSimulationRunner.Step(dt)`

```mermaid
sequenceDiagram
    participant UI as GameBootstrapper / UI
    participant Runner as MatchSimulationRunner
    participant Role as IRoleAssigner (TV2)
    participant Planner as ITacticalPlanner + IAIBehavior (TV2)
    participant Solver as IPhysicsSolver (TV1)
    participant Coll as ICollisionEngine (TV1)
    participant SM as MatchStateMachine (TV2)
    participant Bus as IMatchEventPublisher

    UI->>Runner: Step(deltaTime)
    Runner->>Runner: SolverGuard.ValidateTimeStep(deltaTime)
    Runner->>Role: AssignRoles(_allDiscs, _humanControlledDiscs, Ball, LeftGoal, RightGoal)
    loop Mỗi cầu thủ AI trong _allDiscs
        Runner->>Planner: ComputePlan(...) + roleBehavior.Decide(...)
        Planner-->>Runner: TacticalPlan(DesiredVelocity, KickDirection, ShouldKick, ShouldUseSkill)
    end
    loop Chia bước con chống xuyên tường (subSteps = ComputePhysicsSubStepCount)
        Runner->>Solver: StepBall(Ball, Material, zoneFriction, subDt)
        Runner->>Solver: StepDisc(disc, Material, discZone, subDt)
        Runner->>Coll: ResolveDiscDisc / ResolveDiscBall / ResolveBallObstacle / ResolveBallWall
    end
    alt Ghi bàn (RightGoal hoặc LeftGoal.IsGoalScored)
        Runner->>SM: RegisterGoal(scoringTeam)
        SM->>Bus: PublishGoalScored(team, BlueScore, RedScore)
    else Đang chạy bình thường
        Runner->>SM: Tick(deltaTime) / ConsumeTimeWhilePaused(deltaTime)
    end
    Runner->>Bus: PublishTelemetry(SimulationTelemetryStep)
    Runner-->>UI: SimulationTelemetryStep
```

### 3.2. Sequence Diagram 2 — Kích hoạt Kỹ năng Chuẩn Live OCP qua GoF Command & Strategy (`ActivateSkillCommand`)

```mermaid
sequenceDiagram
    participant Player as Người chơi ([E] / Chuột phải) hoặc AI
    participant Boot as GameBootstrapper / Runner
    participant Cmd as ActivateSkillCommand
    participant Disc as PlayerDisc (TV1)
    participant Skill as ISkillStrategy (TV1)
    participant Bus as IMatchEventPublisher

    Player->>Boot: Kích hoạt kỹ năng
    Boot->>Cmd: new ActivateSkillCommand(disc, Ball, force, range, dir, EventBus)
    Boot->>Cmd: Execute()
    Cmd->>Disc: TryUseSkill(baseForce, out finalForce)
    Disc->>Skill: OnActivated(this)
    Skill->>Disc: ApplyBuff(...) (Đọc thông số từ balancing.json)
    Disc-->>Cmd: true (WasTriggered)
    Cmd->>Bus: PublishSkillActivated(disc, Skill.Name)
    alt Bóng nằm trong tầm tác động (dist <= kickRange)
        Cmd->>Skill: ApplyBallSkillEffect(disc, Ball, dir, finalForce)
    end
```

### 3.3. Activity Diagram — Thuật toán lặp hội tụ `NewtonInterceptSolver.SolveIntercept` (TV2)

```mermaid
flowchart TD
    A(["Bắt đầu: agentPos, v_agent, Ball(p0, v0)"]) --> B{"v_agent <= 0.05?"}
    B -- Có --> ERR["Ném OutOfDomainParameterException"]
    B -- Không --> C["Tính d0 = ||p0 - agentPos||"]
    C --> D{"d0 < 1e-3?"}
    D -- Có --> RET0(["Trả về (p0, t*=0, iter=0)"])
    D -- Không --> E["Khởi tạo cận dưới lồi: t = Clamp(d0 / (v_agent + ||v0||), 0.02, T_max)"]
    E --> LOOP["iter = 1 .. maxIter"]
    LOOP --> F["Tính p_b(t), v_b(t) tắt dần ma sát gamma"]
    F --> G["Tính g(t) = ||p_b(t) - agentPos||^2 - (v_agent * t)^2"]
    G --> H{"|g(t)| <= epsilon?"}
    H -- Có --> CONV(["Hội tụ: Trả về (p_b(t), t, iter, |g|)"])
    H -- Không --> DG["Tính đạo hàm g'(t) = 2(p_b - agentPos)·v_b - 2 v_agent^2 t"]
    DG --> ZG{"|g'(t)| < 1e-5?"}
    ZG -- Có --> SAFE["Bảo vệ chia 0: t = Clamp(0.75 * t, 0.02, T_max)"]
    ZG -- Không --> NEWTON["Bước Newton có hãm: t = Clamp(t - Clamp(g/g', -0.8, 0.8), 0.01, T_max)"]
    SAFE --> NEXT{"iter < maxIter?"}
    NEWTON --> NEXT
    NEXT -- Có --> LOOP
    NEXT -- Không --> STRICT{"_throwOnNonConvergence?"}
    STRICT -- Có --> EX["Ném NonConvergenceException"]
    STRICT -- Không --> FALL(["Trả về nghiệm xấp xỉ an toàn tại maxIter"])
```

### 3.4. State Diagram — Máy Trạng Thái Rời Rạc `MatchStateMachine` (Bảng Chuyển Trạng Thái `private TransitionTo`)

```mermaid
stateDiagram-v2
    [*] --> Playing : ResetMatch()
    Playing --> Paused : TogglePause() / SetPaused(true)
    Paused --> Playing : TogglePause() / SetPaused(false)
    Paused --> Paused : ConsumeTimeWhilePaused(dt) [TimeRemaining > 0]
    Paused --> Ended : ConsumeTimeWhilePaused(dt) [TimeRemaining <= 0]
    Playing --> GoalCelebration : RegisterGoal(team) [State == Playing]
    GoalCelebration --> Playing : ResumeAfterGoal() [Sau 1.2s giao bóng lại]
    GoalCelebration --> Ended : ForceEndMatch() [Mode == SuddenDeath]
    Playing --> Ended : Tick(dt) [TimeRemaining <= 0]
    Ended --> Playing : ResetMatch()
    note right of Ended
        TransitionTo là private:
        Bảng IsValidTransition chặn tuyệt đối
        Ended -> Paused, Ended -> GoalCelebration,
        Paused -> GoalCelebration, GoalCelebration -> Paused
        bằng InvalidMatchStateException!
    end note
```

---

## 4. Ma Trận Truy Vết Kiểm Thử (Traceability Matrix — 63/63 Tests PASS 100%)

| Nhóm / SV | Mã Test | Đặc tả Toán / Vật lý / Luật / Hồi quy | Kỹ thuật (EP/BVA/Mock/Giải tích) | Tệp Kiểm thử |
| :--- | :--- | :--- | :--- | :--- |
| **TV1** | `TC01`..`TC03` | Chặn `NaN`/`Inf`, chia 0, $h \le 0$, $h > 0.25$, $m \le 0$, $\mu < 0$ | BVA + Ca bệnh lý số học | `TV1_PhysicsAndDomainTests.cs` |
| **TV1** | `TC04`..`TC07` | Xếp chồng Decorator, Slingshot Flick, `IcePatch`/`Bumper`, phản xạ tường $e$ | EP + Biến đổi xung lượng | `TV1_PhysicsAndDomainTests.cs` |
| **TV1** | `TC08`..`TC10` | Chặn `NaN` Telemetry + **Cô lập TV2 bằng `StubStationaryPlanner` & `SpyMatchEventBus`** | Stub / Spy tách phân hệ | `TV1_PhysicsAndDomainTests.cs` |
| **TV2** | `TC11`..`TC12` | Hội tụ nghiệm đón sớm nhất $t_1^* = 1.0\text{s}$ & ném `NonConvergenceException` | Giải tích đa thức + BVA `maxIter=1` | `TV2_TacticsAndStateTests.cs` |
| **TV2** | `TC13`..`TC15` | Trường thế né `PinballBumper`, giãn cách đồng đội & vùng quyết định `UtilityAI` | EP gradien trường thế | `TV2_TacticsAndStateTests.cs` |
| **TV2** | `TC16`..`TC19` | Bảng Guard `private TransitionTo` + **Cô lập TV1 bằng `FakeKinematicSolver` & `StubPassThroughCollision`** | State Guard + Fake/Stub tách phân hệ | `TV2_TacticsAndStateTests.cs` |
| **TV2** | `TC20`..`TC24` | Phân vai động 3v3 (`Chaser "Mine!"` / `Support` / `Sweeper`), cua vòng sau bóng có bù quán tính, Sweeper chặn thẳng trục sút & tỉ lệ tốc độ húc bóng $\sim 2\times$ | Kiểm chứng động lực học & AI đa tác tử | `TV2_TacticsAndStateTests.cs` |
| **Liên hợp** | `SV01`..`SV03` | Nghiệm giải tích xoáy Magnus $e^{i\omega t}$, tắt dần $e^{-\gamma t}$ & Bảo toàn $(\vec{p}, E)$ đàn hồi | Đối chứng Giải tích & Bảo toàn ($\varepsilon=10^{-4}$) | `ScientificVerificationTests.cs` |
| **Liên hợp** | `SV04`, `SV08` | Kiểm chứng bậc hội tụ $p = \log_2(e(h)/e(h/2))$: Euler $\approx 1$, Verlet $\approx 2$, RK4 $\approx 4$ & Benchmark 4 cỡ `N` | Hội tụ số & Độ phức tạp | `ScientificVerificationTests.cs` |
| **Liên hợp** | `SV05`..`SV07`, `SV09`..`SV10` | Gôn điều hòa $\sin(\omega t)$, Cross-Module LSP (`SpeedsterDisc`/`BossCaptainDisc`), tái lập `Seed` 100%, Command Swap | Bất biến Liên phân hệ & GoF | `ScientificVerificationTests.cs` |
| **Hồi quy (Bug Log)** | `RT01`..`RT10` | Khóa 8 lỗi thực tế + đỡ bóng/dẫn bóng sát chân: `OnScoreRestored`, `ConsumeTimeWhilePaused`, Save/Load `Velocity`/`Cooldown`/`GoalPhase`/`RNG`, Live OCP `OnActivated`, chống xuyên tường `h=0.05s`, `SpawnPosition` 2v2 & Hòa `Draw`, `ConfigLoadException` & `StubRoleAssigner`, bất biến `PlayerDisc`, `SuddenDeath`, đỡ bước một & dẫn bóng dính chân (`e=0.16`) | Regression + Stub/Fake `ISaveStorage` / `IRoleAssigner` | `RegressionAndBugLogTests.cs` |
| **League & Gameplay** | `LG01`..`LG06` | Lịch thi đấu Berger 8 đội – 14 vòng (56 trận lượt đi/về), tái lập Seed League & Save/Load, 6 bậc tiêu chí phụ (`Points→Wins→GD→GF→H2H→Lots`), đội hình `4v4` & độ khó `Easy/Normal/Hard`, `PassBallCommand` (`R/I`), hiệp phụ `Golden Goal` | Domain Service + Deterministic Seed + Command | `LeagueAndGameplayUiTests.cs` |
| **LAN & Audio Events** | `LAN01`..`LAN07` | WireCodec round-trip & chặn gói `NaN`/`Infinity` (`NetworkConnectionException`), UDP Auto-Discovery & hết hạn phòng (`> 4.5s`), bắt tay Lobby & Ready Guard, đồng bộ vật lý Host-Authoritative Input → Snapshot, phục hồi rớt mạng & chặn port ngoài miền `[1024, 65535]`, phân tách `GoalPost` vs `Wall`, sự kiện `Pass` riêng cho `sfx_pass` | DIP `LoopbackLanTransport` In-Memory + BVA | `LanNetworkingTests.cs` |
| **Nền tảng** | `Phase1` & `PlayerDisc` (6 ca) | Stamina `[0, Max]`, Cooldown `5s`, Decorator cơ bản, Boss Captain LSP | Unit Test nền tảng | `Phase1CoreTests.cs`, `PlayerDiscTests.cs` |

---

## 5. Cẩm Nang Vấn Đáp Sống (Live OCP, Live Fault-Injection & Phản Biện Đánh Đổi W)

### 5.1. Kịch bản Live OCP (2–3 phút tắt AI, 0 dòng sửa `PlayerDisc` hay `MatchSimulationRunner`)
- **Đề bài cho TV1**:
  - *Cách A (Thêm Bộ giải số)*: Tạo lớp mới `MidpointSolver : IPhysicsSolver` rồi truyền vào `new SwapSolverCommand(runner, new MidpointSolver())` — **0 dòng sửa đổi trong `MatchSimulationRunner`**.
  - *Cách B (Thêm Kỹ năng thứ 5)*: Tạo lớp mới `ChipLobSkill : ISkillStrategy` cài đặt `OnActivated(PlayerDisc owner)` và `ApplyBallSkillEffect(...)` rồi gắn `disc.SetSkill(new ChipLobSkill())` — **0 dòng sửa đổi trong `PlayerDisc` và `ActivateSkillCommand`**.
- **Đề bài cho TV2**: Tạo lớp mới `ManMarkingPlanner : ITacticalPlanner` (hoặc `ZoneRoleAssigner : IRoleAssigner`) rồi tiêm vào `MatchSimulationRunner` — **0 dòng sửa đổi trong `MatchSimulationRunner`**.

### 5.2. Kịch bản Live Fault-Injection (30 giây bắt lỗi tức thì)
1. Mở `Assets/Scripts/Core/Solvers/BallTrajectorySolver.cs` tại lớp `RungeKutta4Solver.StepBall`, đổi hệ số `2f * k2.DPos` thành `4f * k2.DPos`.
2. Chạy `powershell -ExecutionPolicy Bypass -File Tools\RunHeadlessTests.ps1`.
3. Cả **`SV01_AnalyticalMagnusTrajectory_RK4`** và **`SV04_ConvergenceOrderComparison`** lập tức chuyển sang **FAIL đỏ** (bậc hội tụ tụt từ `~4.0` xuống `~1.0`). Hoàn tác lại `2f * k2.DPos` → **63/63 PASS xanh 100%**.
