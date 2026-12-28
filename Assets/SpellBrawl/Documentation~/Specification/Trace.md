# Обратная трассировка

[Спецификация](README.md) · Формируется Tools/Spec/check.py. Связь указывает на место проверки, не гарантирует покрытие каждого условия.

## Реализация

| Файл | Требования |
|---|---|
| [Scripts/Core/AssemblyInfo.cs](../../../../Assets/SpellBrawl/Scripts/Core/AssemblyInfo.cs) | [CORE-04](Scripts/Core.md) |
| [Scripts/Core/DressingRoom.cs](../../../../Assets/SpellBrawl/Scripts/Core/DressingRoom.cs) | [CORE-03](Scripts/Core.md), [CORE-06](Scripts/Core.md), [GAL-02](Scripts/Galleries.md), [MODEL-02](Scripts/Models.md), [UI-28](Scripts/Local.md) |
| [Scripts/Core/GameEntry.cs](../../../../Assets/SpellBrawl/Scripts/Core/GameEntry.cs) | [CORE-01](Scripts/Core.md), [CORE-02](Scripts/Core.md) |
| [Scripts/Core/WorldView.cs](../../../../Assets/SpellBrawl/Scripts/Core/WorldView.cs) | [CORE-01](Scripts/Core.md), [CORE-03](Scripts/Core.md), [CORE-05](Scripts/Core.md), [CORE-06](Scripts/Core.md), [ENV-01](Scripts/Environment.md), [GAL-01](Scripts/Galleries.md), [GAL-03](Scripts/Galleries.md) |
| [Scripts/Effects/MageEffects.cs](../../../../Assets/SpellBrawl/Scripts/Effects/MageEffects.cs) | [FX-03](Scripts/Effects.md), [FX-04](Scripts/Effects.md), [GAL-03](Scripts/Galleries.md) |
| [Scripts/Effects/ProjectileView.cs](../../../../Assets/SpellBrawl/Scripts/Effects/ProjectileView.cs) | [FX-05](Scripts/Effects.md) |
| [Scripts/Effects/SpellClips.cs](../../../../Assets/SpellBrawl/Scripts/Effects/SpellClips.cs) | [FX-01](Scripts/Effects.md) |
| [Scripts/Effects/SpellTimeline.cs](../../../../Assets/SpellBrawl/Scripts/Effects/SpellTimeline.cs) | [FX-01](Scripts/Effects.md), [FX-02](Scripts/Effects.md) |
| [Scripts/Effects/SpellView.cs](../../../../Assets/SpellBrawl/Scripts/Effects/SpellView.cs) | [CORE-06](Scripts/Core.md), [FX-01](Scripts/Effects.md), [FX-02](Scripts/Effects.md), [FX-04](Scripts/Effects.md), [FX-05](Scripts/Effects.md) |
| [Scripts/Effects/StatusSprites.cs](../../../../Assets/SpellBrawl/Scripts/Effects/StatusSprites.cs) | [FX-03](Scripts/Effects.md) |
| [Scripts/Environment/ArenaView.cs](../../../../Assets/SpellBrawl/Scripts/Environment/ArenaView.cs) | [CORE-06](Scripts/Core.md), [ENV-01](Scripts/Environment.md), [ENV-02](Scripts/Environment.md), [ENV-03](Scripts/Environment.md), [UI-28](Scripts/Local.md) |
| [Scripts/Galleries/EffectGallery.cs](../../../../Assets/SpellBrawl/Scripts/Galleries/EffectGallery.cs) | [GAL-03](Scripts/Galleries.md), [GAL-04](Scripts/Galleries.md), [GAL-06](Scripts/Galleries.md) |
| [Scripts/Galleries/Gallery.cs](../../../../Assets/SpellBrawl/Scripts/Galleries/Gallery.cs) | [CORE-03](Scripts/Core.md), [CORE-06](Scripts/Core.md), [GAL-01](Scripts/Galleries.md), [GAL-02](Scripts/Galleries.md), [GAL-03](Scripts/Galleries.md), [GAL-04](Scripts/Galleries.md), [GAL-05](Scripts/Galleries.md), [GAL-06](Scripts/Galleries.md) |
| [Scripts/Galleries/ModelGallery.cs](../../../../Assets/SpellBrawl/Scripts/Galleries/ModelGallery.cs) | [GAL-02](Scripts/Galleries.md), [GAL-06](Scripts/Galleries.md) |
| [Scripts/Galleries/SpellDemo.cs](../../../../Assets/SpellBrawl/Scripts/Galleries/SpellDemo.cs) | [GAL-01](Scripts/Galleries.md) |
| [Scripts/Galleries/SpellGallery.cs](../../../../Assets/SpellBrawl/Scripts/Galleries/SpellGallery.cs) | [GAL-01](Scripts/Galleries.md), [GAL-04](Scripts/Galleries.md), [GAL-06](Scripts/Galleries.md), [UI-26](Scripts/Local.md), [UI-27](Scripts/Local.md) |
| [Scripts/Local/CombatBindings.cs](../../../../Assets/SpellBrawl/Scripts/Local/CombatBindings.cs) | [UI-13](Scripts/Local.md), [UI-29](Scripts/Local.md) |
| [Scripts/Local/DocumentControls.cs](../../../../Assets/SpellBrawl/Scripts/Local/DocumentControls.cs) | [UI-18](Scripts/Local.md), [UI-25](Scripts/Local.md), [UI-27](Scripts/Local.md) |
| [Scripts/Local/DocumentView.cs](../../../../Assets/SpellBrawl/Scripts/Local/DocumentView.cs) | [CORE-01](Scripts/Core.md), [CORE-06](Scripts/Core.md), [CORE-07](Scripts/Core.md), [GAL-06](Scripts/Galleries.md), [UI-18](Scripts/Local.md), [UI-28](Scripts/Local.md) |
| [Scripts/Local/DraftDocument.cs](../../../../Assets/SpellBrawl/Scripts/Local/DraftDocument.cs) | [UI-07](Scripts/Local.md), [UI-26](Scripts/Local.md), [UI-27](Scripts/Local.md) |
| [Scripts/Local/GameInput.cs](../../../../Assets/SpellBrawl/Scripts/Local/GameInput.cs) | [UI-12](Scripts/Local.md), [UI-13](Scripts/Local.md), [UI-15](Scripts/Local.md) |
| [Scripts/Local/GameSettings.cs](../../../../Assets/SpellBrawl/Scripts/Local/GameSettings.cs) | [UI-19](Scripts/Local.md), [UI-20](Scripts/Local.md), [UI-29](Scripts/Local.md) |
| [Scripts/Local/HomeDocument.cs](../../../../Assets/SpellBrawl/Scripts/Local/HomeDocument.cs) | [UI-01](Scripts/Local.md), [UI-03](Scripts/Local.md), [UI-04](Scripts/Local.md), [UI-25](Scripts/Local.md), [UI-28](Scripts/Local.md) |
| [Scripts/Local/Icons.cs](../../../../Assets/SpellBrawl/Scripts/Local/Icons.cs) | [SIM-05](Scripts/Simulation.md), [UI-07](Scripts/Local.md), [UI-26](Scripts/Local.md) |
| [Scripts/Local/LocalAudio.cs](../../../../Assets/SpellBrawl/Scripts/Local/LocalAudio.cs) | [UI-20](Scripts/Local.md) |
| [Scripts/Local/LocalClipboard.cs](../../../../Assets/SpellBrawl/Scripts/Local/LocalClipboard.cs) | [UI-04](Scripts/Local.md), [UI-06](Scripts/Local.md) |
| [Scripts/Local/LocalControls.cs](../../../../Assets/SpellBrawl/Scripts/Local/LocalControls.cs) | [UI-10](Scripts/Local.md), [UI-12](Scripts/Local.md), [UI-13](Scripts/Local.md), [UI-14](Scripts/Local.md), [UI-15](Scripts/Local.md), [UI-16](Scripts/Local.md), [UI-29](Scripts/Local.md) |
| [Scripts/Local/LocalGame.cs](../../../../Assets/SpellBrawl/Scripts/Local/LocalGame.cs) | [CORE-01](Scripts/Core.md), [CORE-03](Scripts/Core.md), [CORE-05](Scripts/Core.md), [CORE-06](Scripts/Core.md), [CORE-07](Scripts/Core.md), [GAL-06](Scripts/Galleries.md), [NET-09](Scripts/Networking.md), [UI-01](Scripts/Local.md), [UI-02](Scripts/Local.md), [UI-03](Scripts/Local.md), [UI-04](Scripts/Local.md), [UI-07](Scripts/Local.md), [UI-08](Scripts/Local.md), [UI-10](Scripts/Local.md), [UI-11](Scripts/Local.md), [UI-12](Scripts/Local.md), [UI-16](Scripts/Local.md), [UI-17](Scripts/Local.md), [UI-19](Scripts/Local.md), [UI-23](Scripts/Local.md) |
| [Scripts/Local/LocalHud.cs](../../../../Assets/SpellBrawl/Scripts/Local/LocalHud.cs) | [UI-08](Scripts/Local.md), [UI-09](Scripts/Local.md), [UI-10](Scripts/Local.md), [UI-26](Scripts/Local.md) |
| [Scripts/Local/LocalLobby.cs](../../../../Assets/SpellBrawl/Scripts/Local/LocalLobby.cs) | [UI-05](Scripts/Local.md), [UI-06](Scripts/Local.md) |
| [Scripts/Local/LocalOutfit.cs](../../../../Assets/SpellBrawl/Scripts/Local/LocalOutfit.cs) | [GAL-02](Scripts/Galleries.md), [GAL-06](Scripts/Galleries.md), [UI-02](Scripts/Local.md), [UI-26](Scripts/Local.md) |
| [Scripts/Local/LocalPanels.cs](../../../../Assets/SpellBrawl/Scripts/Local/LocalPanels.cs) | [UI-01](Scripts/Local.md), [UI-03](Scripts/Local.md), [UI-17](Scripts/Local.md), [UI-18](Scripts/Local.md), [UI-29](Scripts/Local.md) |
| [Scripts/Local/LocalResults.cs](../../../../Assets/SpellBrawl/Scripts/Local/LocalResults.cs) | [SIM-17](Scripts/Simulation.md), [UI-11](Scripts/Local.md) |
| [Scripts/Local/LocalRooms.cs](../../../../Assets/SpellBrawl/Scripts/Local/LocalRooms.cs) | [UI-01](Scripts/Local.md), [UI-04](Scripts/Local.md), [UI-11](Scripts/Local.md), [UI-23](Scripts/Local.md), [UI-24](Scripts/Local.md) |
| [Scripts/Local/LocalSettings.cs](../../../../Assets/SpellBrawl/Scripts/Local/LocalSettings.cs) | [UI-19](Scripts/Local.md), [UI-21](Scripts/Local.md), [UI-22](Scripts/Local.md), [UI-27](Scripts/Local.md), [UI-29](Scripts/Local.md) |
| [Scripts/Local/LocalStatistics.cs](../../../../Assets/SpellBrawl/Scripts/Local/LocalStatistics.cs) | [REL-01](Editor.md), [STAT-01](Scripts/Statistics.md), [STAT-02](Scripts/Statistics.md), [STAT-04](Scripts/Statistics.md), [STAT-05](Scripts/Statistics.md) |
| [Scripts/Local/LocalUi.cs](../../../../Assets/SpellBrawl/Scripts/Local/LocalUi.cs) | [UI-16](Scripts/Local.md), [UI-18](Scripts/Local.md) |
| [Scripts/Local/MenuArt.cs](../../../../Assets/SpellBrawl/Scripts/Local/MenuArt.cs) | [UI-16](Scripts/Local.md), [UI-18](Scripts/Local.md) |
| [Scripts/Local/MetricaReport.cs](../../../../Assets/SpellBrawl/Scripts/Local/MetricaReport.cs) | [STAT-04](Scripts/Statistics.md), [STAT-05](Scripts/Statistics.md) |
| [Scripts/Local/OutfitEditor.cs](../../../../Assets/SpellBrawl/Scripts/Local/OutfitEditor.cs) | [GAL-02](Scripts/Galleries.md), [MODEL-01](Scripts/Models.md), [UI-02](Scripts/Local.md) |
| [Scripts/Local/OverlayDocument.cs](../../../../Assets/SpellBrawl/Scripts/Local/OverlayDocument.cs) | [CORE-01](Scripts/Core.md), [CORE-07](Scripts/Core.md), [GAL-05](Scripts/Galleries.md), [GAL-06](Scripts/Galleries.md), [UI-01](Scripts/Local.md), [UI-04](Scripts/Local.md), [UI-08](Scripts/Local.md), [UI-16](Scripts/Local.md), [UI-17](Scripts/Local.md), [UI-18](Scripts/Local.md), [UI-22](Scripts/Local.md), [UI-24](Scripts/Local.md), [UI-25](Scripts/Local.md) |
| [Scripts/Local/PlayerFields.cs](../../../../Assets/SpellBrawl/Scripts/Local/PlayerFields.cs) | [UI-01](Scripts/Local.md), [UI-03](Scripts/Local.md), [UI-15](Scripts/Local.md) |
| [Scripts/Local/PrefabSlot.cs](../../../../Assets/SpellBrawl/Scripts/Local/PrefabSlot.cs) | [REL-08](Editor.md), [UI-18](Scripts/Local.md), [UI-25](Scripts/Local.md), [UI-26](Scripts/Local.md), [UI-27](Scripts/Local.md) |
| [Scripts/Local/RoomClient.cs](../../../../Assets/SpellBrawl/Scripts/Local/RoomClient.cs) | [NET-01](Scripts/Networking.md), [NET-02](Scripts/Networking.md), [NET-05](Scripts/Networking.md), [NET-06](Scripts/Networking.md), [NET-09](Scripts/Networking.md), [NET-10](Scripts/Networking.md), [NET-12](Scripts/Networking.md), [REL-09](Editor.md), [UI-04](Scripts/Local.md), [UI-05](Scripts/Local.md), [UI-23](Scripts/Local.md), [UI-24](Scripts/Local.md) |
| [Scripts/Local/RoomClientRelay.cs](../../../../Assets/SpellBrawl/Scripts/Local/RoomClientRelay.cs) | [NET-03](Scripts/Networking.md) |
| [Scripts/Local/ScreenLayers.cs](../../../../Assets/SpellBrawl/Scripts/Local/ScreenLayers.cs) | [CORE-01](Scripts/Core.md), [CORE-05](Scripts/Core.md), [CORE-07](Scripts/Core.md), [UI-01](Scripts/Local.md), [UI-04](Scripts/Local.md), [UI-18](Scripts/Local.md), [UI-28](Scripts/Local.md) |
| [Scripts/Local/SettingsPanel.cs](../../../../Assets/SpellBrawl/Scripts/Local/SettingsPanel.cs) | [UI-15](Scripts/Local.md), [UI-19](Scripts/Local.md), [UI-21](Scripts/Local.md), [UI-22](Scripts/Local.md), [UI-29](Scripts/Local.md) |
| [Scripts/Local/TouchControls.cs](../../../../Assets/SpellBrawl/Scripts/Local/TouchControls.cs) | [UI-14](Scripts/Local.md), [UI-15](Scripts/Local.md) |
| [Scripts/Local/TouchHud.cs](../../../../Assets/SpellBrawl/Scripts/Local/TouchHud.cs) | [UI-08](Scripts/Local.md), [UI-14](Scripts/Local.md) |
| [Scripts/Models/MageAfterimages.cs](../../../../Assets/SpellBrawl/Scripts/Models/MageAfterimages.cs) | [MODEL-03](Scripts/Models.md) |
| [Scripts/Models/MageAnimationSettings.cs](../../../../Assets/SpellBrawl/Scripts/Models/MageAnimationSettings.cs) | [MODEL-04](Scripts/Models.md), [UI-10](Scripts/Local.md) |
| [Scripts/Models/MageModel.cs](../../../../Assets/SpellBrawl/Scripts/Models/MageModel.cs) | [CORE-06](Scripts/Core.md), [MODEL-01](Scripts/Models.md), [MODEL-02](Scripts/Models.md), [MODEL-03](Scripts/Models.md), [MODEL-04](Scripts/Models.md), [REL-07](Editor.md) |
| [Scripts/Models/MageParts.cs](../../../../Assets/SpellBrawl/Scripts/Models/MageParts.cs) | [MODEL-01](Scripts/Models.md), [MODEL-02](Scripts/Models.md), [REL-07](Editor.md) |
| [Scripts/Networking/BrowserSession.cs](../../../../Assets/SpellBrawl/Scripts/Networking/BrowserSession.cs) | [NET-05](Scripts/Networking.md), [SRV-08](Scripts/Server.md), [STAT-03](Scripts/Statistics.md), [UI-23](Scripts/Local.md) |
| [Scripts/Networking/Checkpoint.cs](../../../../Assets/SpellBrawl/Scripts/Networking/Checkpoint.cs) | [NET-08](Scripts/Networking.md) |
| [Scripts/Networking/Controls.cs](../../../../Assets/SpellBrawl/Scripts/Networking/Controls.cs) | [NET-10](Scripts/Networking.md), [NET-12](Scripts/Networking.md) |
| [Scripts/Networking/PeerNetwork.cs](../../../../Assets/SpellBrawl/Scripts/Networking/PeerNetwork.cs) | [NET-12](Scripts/Networking.md) |
| [Scripts/Networking/Prediction.cs](../../../../Assets/SpellBrawl/Scripts/Networking/Prediction.cs) | [CORE-05](Scripts/Core.md), [NET-09](Scripts/Networking.md), [NET-10](Scripts/Networking.md), [NET-11](Scripts/Networking.md), [NET-12](Scripts/Networking.md) |
| [Scripts/Networking/RelayAllocation.cs](../../../../Assets/SpellBrawl/Scripts/Networking/RelayAllocation.cs) | [NET-03](Scripts/Networking.md), [NET-04](Scripts/Networking.md) |
| [Scripts/Networking/RelayPlay.cs](../../../../Assets/SpellBrawl/Scripts/Networking/RelayPlay.cs) | [NET-01](Scripts/Networking.md), [NET-02](Scripts/Networking.md) |
| [Scripts/Networking/RoomNetworkSettings.cs](../../../../Assets/SpellBrawl/Scripts/Networking/RoomNetworkSettings.cs) | [NET-01](Scripts/Networking.md) |
| [Scripts/Networking/RoomWire.cs](../../../../Assets/SpellBrawl/Scripts/Networking/RoomWire.cs) | [NET-07](Scripts/Networking.md) |
| [Scripts/Networking/UnityRoomHost.cs](../../../../Assets/SpellBrawl/Scripts/Networking/UnityRoomHost.cs) | [NET-03](Scripts/Networking.md), [NET-07](Scripts/Networking.md), [NET-12](Scripts/Networking.md), [SRV-01](Scripts/Server.md) |
| [Scripts/Networking/UnityRoomTransport.cs](../../../../Assets/SpellBrawl/Scripts/Networking/UnityRoomTransport.cs) | [NET-03](Scripts/Networking.md), [NET-06](Scripts/Networking.md), [NET-07](Scripts/Networking.md) |
| [Scripts/Server/ArenaApi.cs](../../../../Assets/SpellBrawl/Scripts/Server/ArenaApi.cs) | [NET-04](Scripts/Networking.md), [NET-08](Scripts/Networking.md), [ROOM-02](Scripts/Server.md), [ROOM-03](Scripts/Server.md), [ROOM-04](Scripts/Server.md), [ROOM-08](Scripts/Server.md), [ROOM-09](Scripts/Server.md), [ROOM-10](Scripts/Server.md), [SRV-03](Scripts/Server.md), [SRV-04](Scripts/Server.md), [SRV-05](Scripts/Server.md), [STAT-06](Scripts/Statistics.md) |
| [Scripts/Server/DedicatedServer.cs](../../../../Assets/SpellBrawl/Scripts/Server/DedicatedServer.cs) | [REL-09](Editor.md), [SRV-01](Scripts/Server.md), [SRV-06](Scripts/Server.md) |
| [Scripts/Server/Protocol.cs](../../../../Assets/SpellBrawl/Scripts/Server/Protocol.cs) | [NET-02](Scripts/Networking.md), [NET-08](Scripts/Networking.md), [SRV-03](Scripts/Server.md) |
| [Scripts/Server/Room.cs](../../../../Assets/SpellBrawl/Scripts/Server/Room.cs) | [NET-08](Scripts/Networking.md), [ROOM-01](Scripts/Server.md), [ROOM-02](Scripts/Server.md), [ROOM-03](Scripts/Server.md), [ROOM-04](Scripts/Server.md), [ROOM-05](Scripts/Server.md), [ROOM-06](Scripts/Server.md), [ROOM-07](Scripts/Server.md), [ROOM-08](Scripts/Server.md), [ROOM-10](Scripts/Server.md), [SIM-16](Scripts/Simulation.md), [SRV-04](Scripts/Server.md), [SRV-05](Scripts/Server.md) |
| [Scripts/Server/SeatSession.cs](../../../../Assets/SpellBrawl/Scripts/Server/SeatSession.cs) | [NET-05](Scripts/Networking.md), [SRV-08](Scripts/Server.md) |
| [Scripts/Server/Share.cs](../../../../Assets/SpellBrawl/Scripts/Server/Share.cs) | [SRV-02](Scripts/Server.md) |
| [Scripts/Server/Statistics.cs](../../../../Assets/SpellBrawl/Scripts/Server/Statistics.cs) | [STAT-06](Scripts/Statistics.md) |
| [Scripts/Server/Store.cs](../../../../Assets/SpellBrawl/Scripts/Server/Store.cs) | [ROOM-03](Scripts/Server.md), [ROOM-09](Scripts/Server.md), [SRV-06](Scripts/Server.md), [SRV-07](Scripts/Server.md), [STAT-06](Scripts/Statistics.md) |
| [Scripts/Server/UnityArenaServer.cs](../../../../Assets/SpellBrawl/Scripts/Server/UnityArenaServer.cs) | [NET-03](Scripts/Networking.md), [NET-04](Scripts/Networking.md), [ROOM-10](Scripts/Server.md), [SRV-03](Scripts/Server.md), [SRV-06](Scripts/Server.md) |
| [Scripts/Server/WebHost.cs](../../../../Assets/SpellBrawl/Scripts/Server/WebHost.cs) | [SRV-01](Scripts/Server.md), [SRV-02](Scripts/Server.md), [SRV-08](Scripts/Server.md) |
| [Scripts/Simulation/Cards.cs](../../../../Assets/SpellBrawl/Scripts/Simulation/Cards.cs) | [SIM-01](Scripts/Simulation.md), [SIM-05](Scripts/Simulation.md) |
| [Scripts/Simulation/Combat.cs](../../../../Assets/SpellBrawl/Scripts/Simulation/Combat.cs) | [NET-11](Scripts/Networking.md), [SIM-15](Scripts/Simulation.md), [SIM-18](Scripts/Simulation.md), [SIM-20](Scripts/Simulation.md), [SIM-21](Scripts/Simulation.md), [SIM-22](Scripts/Simulation.md), [SIM-25](Scripts/Simulation.md), [SIM-26](Scripts/Simulation.md), [SIM-27](Scripts/Simulation.md), [SIM-31](Scripts/Simulation.md), [SIM-33](Scripts/Simulation.md) |
| [Scripts/Simulation/DraftRules.cs](../../../../Assets/SpellBrawl/Scripts/Simulation/DraftRules.cs) | [ROOM-05](Scripts/Server.md), [SIM-01](Scripts/Simulation.md), [SIM-02](Scripts/Simulation.md) |
| [Scripts/Simulation/Maps.cs](../../../../Assets/SpellBrawl/Scripts/Simulation/Maps.cs) | [SIM-12](Scripts/Simulation.md), [SIM-13](Scripts/Simulation.md), [SIM-16](Scripts/Simulation.md) |
| [Scripts/Simulation/Match.cs](../../../../Assets/SpellBrawl/Scripts/Simulation/Match.cs) | [BAL-01](Editor.md), [CORE-04](Scripts/Core.md), [ROOM-07](Scripts/Server.md), [SIM-04](Scripts/Simulation.md), [SIM-06](Scripts/Simulation.md), [SIM-07](Scripts/Simulation.md), [SIM-08](Scripts/Simulation.md), [SIM-09](Scripts/Simulation.md), [SIM-12](Scripts/Simulation.md), [SIM-13](Scripts/Simulation.md), [SIM-14](Scripts/Simulation.md), [SIM-17](Scripts/Simulation.md), [SIM-22](Scripts/Simulation.md) |
| [Scripts/Simulation/Movement.cs](../../../../Assets/SpellBrawl/Scripts/Simulation/Movement.cs) | [SIM-07](Scripts/Simulation.md), [SIM-10](Scripts/Simulation.md), [SIM-11](Scripts/Simulation.md), [SIM-12](Scripts/Simulation.md), [SIM-14](Scripts/Simulation.md), [SIM-15](Scripts/Simulation.md), [SIM-16](Scripts/Simulation.md), [SIM-24](Scripts/Simulation.md), [SIM-27](Scripts/Simulation.md) |
| [Scripts/Simulation/ProjectilesAndZones.cs](../../../../Assets/SpellBrawl/Scripts/Simulation/ProjectilesAndZones.cs) | [SIM-06](Scripts/Simulation.md), [SIM-16](Scripts/Simulation.md), [SIM-21](Scripts/Simulation.md), [SIM-25](Scripts/Simulation.md), [SIM-27](Scripts/Simulation.md), [SIM-28](Scripts/Simulation.md), [SIM-29](Scripts/Simulation.md), [SIM-30](Scripts/Simulation.md), [SIM-31](Scripts/Simulation.md), [SIM-32](Scripts/Simulation.md) |
| [Scripts/Simulation/SoloSession.cs](../../../../Assets/SpellBrawl/Scripts/Simulation/SoloSession.cs) | [SIM-03](Scripts/Simulation.md), [SIM-04](Scripts/Simulation.md), [SIM-09](Scripts/Simulation.md), [SIM-34](Scripts/Simulation.md), [UI-03](Scripts/Local.md) |
| [Scripts/Simulation/Spells.cs](../../../../Assets/SpellBrawl/Scripts/Simulation/Spells.cs) | [SIM-11](Scripts/Simulation.md), [SIM-18](Scripts/Simulation.md), [SIM-19](Scripts/Simulation.md), [SIM-23](Scripts/Simulation.md), [SIM-32](Scripts/Simulation.md) |
| [Scripts/Simulation/SpellTuning.cs](../../../../Assets/SpellBrawl/Scripts/Simulation/SpellTuning.cs) | [BAL-01](Editor.md), [BAL-02](Editor.md), [SIM-19](Scripts/Simulation.md) |
| [Scripts/Simulation/State.cs](../../../../Assets/SpellBrawl/Scripts/Simulation/State.cs) | [SIM-06](Scripts/Simulation.md), [SIM-28](Scripts/Simulation.md) |
| [Scripts/Simulation/Status.cs](../../../../Assets/SpellBrawl/Scripts/Simulation/Status.cs) | [SIM-21](Scripts/Simulation.md), [SIM-23](Scripts/Simulation.md), [SIM-24](Scripts/Simulation.md), [SIM-26](Scripts/Simulation.md), [SIM-33](Scripts/Simulation.md) |
| [Scripts/Statistics/RoundMetrics.cs](../../../../Assets/SpellBrawl/Scripts/Statistics/RoundMetrics.cs) | [STAT-01](Scripts/Statistics.md), [STAT-02](Scripts/Statistics.md), [STAT-03](Scripts/Statistics.md), [STAT-04](Scripts/Statistics.md) |
| [Editor/ClientBuild.cs](../../../../Assets/SpellBrawl/Editor/ClientBuild.cs) | [CORE-01](Scripts/Core.md), [REL-03](Editor.md) |
| [Editor/LocalServerPlay.cs](../../../../Assets/SpellBrawl/Editor/LocalServerPlay.cs) | [REL-09](Editor.md) |
| [Editor/PackageBuild.cs](../../../../Assets/SpellBrawl/Editor/PackageBuild.cs) | [REL-02](Editor.md), [REL-05](Editor.md) |
| [Editor/ReleaseVersion.cs](../../../../Assets/SpellBrawl/Editor/ReleaseVersion.cs) | [REL-01](Editor.md), [REL-02](Editor.md), [REL-04](Editor.md) |
| [Editor/SceneUiPreview.cs](../../../../Assets/SpellBrawl/Editor/SceneUiPreview.cs) | [GAL-05](Scripts/Galleries.md), [GAL-06](Scripts/Galleries.md), [REL-08](Editor.md) |
| [Editor/ServerBuild.cs](../../../../Assets/SpellBrawl/Editor/ServerBuild.cs) | [REL-04](Editor.md) |
| [Editor/VisualPrefabs/ArenaBuilder.cs](../../../../Assets/SpellBrawl/Editor/VisualPrefabs/ArenaBuilder.cs) | [ENV-03](Scripts/Environment.md), [REL-07](Editor.md) |
| [Editor/VisualPrefabs/MageBuilder.cs](../../../../Assets/SpellBrawl/Editor/VisualPrefabs/MageBuilder.cs) | [REL-07](Editor.md) |
| [Editor/VisualPrefabs/MageModelEditor.cs](../../../../Assets/SpellBrawl/Editor/VisualPrefabs/MageModelEditor.cs) | [REL-07](Editor.md) |
| [Editor/VisualPrefabs/ProjectileViewEditor.cs](../../../../Assets/SpellBrawl/Editor/VisualPrefabs/ProjectileViewEditor.cs) | [REL-07](Editor.md) |
| [Editor/VisualPrefabs/VisualPrefabBuilder.cs](../../../../Assets/SpellBrawl/Editor/VisualPrefabs/VisualPrefabBuilder.cs) | [REL-07](Editor.md) |
| [Editor/WebBuild.cs](../../../../Assets/SpellBrawl/Editor/WebBuild.cs) | [REL-03](Editor.md), [UI-21](Scripts/Local.md), [UI-28](Scripts/Local.md) |
| [Editor/WebTests.cs](../../../../Assets/SpellBrawl/Editor/WebTests.cs) | [REL-06](Editor.md), [UI-23](Scripts/Local.md) |
| [Plugins/WebGL/Metrica.jslib](../../../../Assets/SpellBrawl/Plugins/WebGL/Metrica.jslib) | [STAT-05](Scripts/Statistics.md) |
| [Plugins/WebGL/WebClipboard.jslib](../../../../Assets/SpellBrawl/Plugins/WebGL/WebClipboard.jslib) | [UI-04](Scripts/Local.md), [UI-06](Scripts/Local.md) |
| [Plugins/WebGL/WebResolution.jslib](../../../../Assets/SpellBrawl/Plugins/WebGL/WebResolution.jslib) | [UI-16](Scripts/Local.md) |
| [Tools/Balance/Experiment.cs](../../../../Tools/Balance/Experiment.cs) | [BAL-01](Editor.md), [BAL-02](Editor.md), [BAL-03](Editor.md) |
| [Tools/Balance/Program.cs](../../../../Tools/Balance/Program.cs) | [BAL-01](Editor.md), [BAL-02](Editor.md), [BAL-03](Editor.md) |
| [Tools/Balance/Report.cs](../../../../Tools/Balance/Report.cs) | [BAL-03](Editor.md) |
| [Tools/Balance/Verification.cs](../../../../Tools/Balance/Verification.cs) | [BAL-01](Editor.md) |

## Наборы Unity

| Набор | Требования |
|---|---|
| [Tests/ArenaAndEffectsTests.cs](../../../../Assets/SpellBrawl/Tests/ArenaAndEffectsTests.cs) | [ENV-01](Scripts/Environment.md), [ENV-02](Scripts/Environment.md), [ENV-03](Scripts/Environment.md), [FX-01](Scripts/Effects.md), [FX-02](Scripts/Effects.md), [UI-28](Scripts/Local.md) |
| [Tests/ButtonAudioTests.cs](../../../../Assets/SpellBrawl/Tests/ButtonAudioTests.cs) | [UI-20](Scripts/Local.md) |
| [Tests/ClientBuildTests.cs](../../../../Assets/SpellBrawl/Tests/ClientBuildTests.cs) | [REL-03](Editor.md), [REL-09](Editor.md) |
| [Tests/CombatReplayTests.cs](../../../../Assets/SpellBrawl/Tests/CombatReplayTests.cs) | [SIM-06](Scripts/Simulation.md), [SIM-10](Scripts/Simulation.md), [SIM-13](Scripts/Simulation.md), [SIM-14](Scripts/Simulation.md), [SIM-15](Scripts/Simulation.md), [SIM-30](Scripts/Simulation.md), [SIM-31](Scripts/Simulation.md), [SIM-32](Scripts/Simulation.md) |
| [Tests/PlayMode/CrossplayTests.cs](../../../../Assets/SpellBrawl/Tests/PlayMode/CrossplayTests.cs) | [ROOM-04](Scripts/Server.md), [ROOM-06](Scripts/Server.md) |
| [Tests/PlayMode/DeathTests.cs](../../../../Assets/SpellBrawl/Tests/PlayMode/DeathTests.cs) | [UI-10](Scripts/Local.md) |
| [Tests/PlayMode/DocumentSceneTests.cs](../../../../Assets/SpellBrawl/Tests/PlayMode/DocumentSceneTests.cs) | [CORE-01](Scripts/Core.md), [CORE-07](Scripts/Core.md), [REL-08](Editor.md), [UI-02](Scripts/Local.md), [UI-08](Scripts/Local.md), [UI-25](Scripts/Local.md), [UI-26](Scripts/Local.md), [UI-27](Scripts/Local.md) |
| [Tests/PlayMode/EffectGalleryTests.cs](../../../../Assets/SpellBrawl/Tests/PlayMode/EffectGalleryTests.cs) | [GAL-03](Scripts/Galleries.md) |
| [Tests/GameInputTests.cs](../../../../Assets/SpellBrawl/Tests/GameInputTests.cs) | [UI-12](Scripts/Local.md), [UI-13](Scripts/Local.md), [UI-15](Scripts/Local.md) |
| [Tests/GameSettingsTests.cs](../../../../Assets/SpellBrawl/Tests/GameSettingsTests.cs) | [MODEL-04](Scripts/Models.md), [UI-20](Scripts/Local.md), [UI-22](Scripts/Local.md), [UI-29](Scripts/Local.md) |
| [Tests/GameplayTests.cs](../../../../Assets/SpellBrawl/Tests/GameplayTests.cs) | [CORE-01](Scripts/Core.md), [GAL-01](Scripts/Galleries.md), [REL-03](Editor.md), [SIM-01](Scripts/Simulation.md), [SIM-03](Scripts/Simulation.md), [SIM-04](Scripts/Simulation.md), [SIM-05](Scripts/Simulation.md), [SIM-09](Scripts/Simulation.md), [SIM-29](Scripts/Simulation.md), [SIM-32](Scripts/Simulation.md), [SIM-34](Scripts/Simulation.md), [UI-02](Scripts/Local.md) |
| [Tests/GhostFormTests.cs](../../../../Assets/SpellBrawl/Tests/GhostFormTests.cs) | [SIM-25](Scripts/Simulation.md), [SIM-29](Scripts/Simulation.md), [SIM-30](Scripts/Simulation.md) |
| [Tests/HudDocumentTests.cs](../../../../Assets/SpellBrawl/Tests/HudDocumentTests.cs) | [REL-08](Editor.md), [UI-08](Scripts/Local.md), [UI-09](Scripts/Local.md), [UI-12](Scripts/Local.md), [UI-18](Scripts/Local.md), [UI-26](Scripts/Local.md) |
| [Tests/LocalUiTests.cs](../../../../Assets/SpellBrawl/Tests/LocalUiTests.cs) | [UI-18](Scripts/Local.md) |
| [Tests/MageModelTests.cs](../../../../Assets/SpellBrawl/Tests/MageModelTests.cs) | [MODEL-01](Scripts/Models.md), [MODEL-02](Scripts/Models.md), [MODEL-03](Scripts/Models.md), [MODEL-04](Scripts/Models.md), [REL-07](Editor.md) |
| [Tests/MetricaReportTests.cs](../../../../Assets/SpellBrawl/Tests/MetricaReportTests.cs) | [STAT-04](Scripts/Statistics.md), [STAT-05](Scripts/Statistics.md) |
| [Tests/MetricsTests.cs](../../../../Assets/SpellBrawl/Tests/MetricsTests.cs) | [SIM-17](Scripts/Simulation.md), [STAT-01](Scripts/Statistics.md), [STAT-02](Scripts/Statistics.md), [STAT-03](Scripts/Statistics.md), [STAT-04](Scripts/Statistics.md) |
| [Tests/MobileViewportTests.cs](../../../../Assets/SpellBrawl/Tests/MobileViewportTests.cs) | [UI-16](Scripts/Local.md) |
| [Tests/PlayMode/ModelGalleryTests.cs](../../../../Assets/SpellBrawl/Tests/PlayMode/ModelGalleryTests.cs) | [GAL-02](Scripts/Galleries.md) |
| [Tests/OutfitDocumentTests.cs](../../../../Assets/SpellBrawl/Tests/OutfitDocumentTests.cs) | [GAL-06](Scripts/Galleries.md), [MODEL-01](Scripts/Models.md), [UI-02](Scripts/Local.md), [UI-26](Scripts/Local.md) |
| [Tests/PeerNetworkTests.cs](../../../../Assets/SpellBrawl/Tests/PeerNetworkTests.cs) | [NET-07](Scripts/Networking.md), [NET-12](Scripts/Networking.md) |
| [Tests/PlayMode/PointerClickTests.cs](../../../../Assets/SpellBrawl/Tests/PlayMode/PointerClickTests.cs) | [UI-02](Scripts/Local.md) |
| [Tests/PredictionTests.cs](../../../../Assets/SpellBrawl/Tests/PredictionTests.cs) | [CORE-05](Scripts/Core.md), [NET-08](Scripts/Networking.md), [NET-10](Scripts/Networking.md), [NET-11](Scripts/Networking.md), [NET-12](Scripts/Networking.md), [SIM-20](Scripts/Simulation.md), [SIM-33](Scripts/Simulation.md) |
| [Tests/RelayArenaTests.cs](../../../../Assets/SpellBrawl/Tests/RelayArenaTests.cs) | [NET-03](Scripts/Networking.md), [NET-04](Scripts/Networking.md), [ROOM-03](Scripts/Server.md) |
| [Tests/RelayRouteTests.cs](../../../../Assets/SpellBrawl/Tests/RelayRouteTests.cs) | [NET-01](Scripts/Networking.md), [NET-02](Scripts/Networking.md), [UI-23](Scripts/Local.md) |
| [Tests/RelayTransportTests.cs](../../../../Assets/SpellBrawl/Tests/RelayTransportTests.cs) | [NET-03](Scripts/Networking.md) |
| [Tests/ReleaseVersionTests.cs](../../../../Assets/SpellBrawl/Tests/ReleaseVersionTests.cs) | [REL-01](Editor.md), [REL-02](Editor.md) |
| [Tests/RenderPipelineTests.cs](../../../../Assets/SpellBrawl/Tests/RenderPipelineTests.cs) | [ENV-03](Scripts/Environment.md), [UI-21](Scripts/Local.md) |
| [Tests/PlayMode/ResultFlowTests.cs](../../../../Assets/SpellBrawl/Tests/PlayMode/ResultFlowTests.cs) | [UI-11](Scripts/Local.md) |
| [Tests/RoomClientTests.cs](../../../../Assets/SpellBrawl/Tests/RoomClientTests.cs) | [NET-05](Scripts/Networking.md), [NET-06](Scripts/Networking.md), [NET-09](Scripts/Networking.md), [UI-04](Scripts/Local.md), [UI-05](Scripts/Local.md), [UI-23](Scripts/Local.md), [UI-24](Scripts/Local.md) |
| [Tests/RoomLayoutTests.cs](../../../../Assets/SpellBrawl/Tests/RoomLayoutTests.cs) | [UI-01](Scripts/Local.md), [UI-05](Scripts/Local.md), [UI-15](Scripts/Local.md), [UI-25](Scripts/Local.md) |
| [Tests/PlayMode/SceneTests.cs](../../../../Assets/SpellBrawl/Tests/PlayMode/SceneTests.cs) | [CORE-03](Scripts/Core.md), [CORE-05](Scripts/Core.md), [CORE-06](Scripts/Core.md), [CORE-07](Scripts/Core.md), [UI-03](Scripts/Local.md) |
| [Tests/SceneStageTests.cs](../../../../Assets/SpellBrawl/Tests/SceneStageTests.cs) | [CORE-01](Scripts/Core.md), [CORE-06](Scripts/Core.md), [ENV-01](Scripts/Environment.md), [MODEL-02](Scripts/Models.md), [REL-08](Editor.md), [UI-20](Scripts/Local.md), [UI-28](Scripts/Local.md) |
| [Tests/ScreenDocumentTests.cs](../../../../Assets/SpellBrawl/Tests/ScreenDocumentTests.cs) | [GAL-04](Scripts/Galleries.md), [REL-08](Editor.md), [UI-07](Scripts/Local.md), [UI-18](Scripts/Local.md), [UI-21](Scripts/Local.md), [UI-25](Scripts/Local.md), [UI-26](Scripts/Local.md), [UI-27](Scripts/Local.md), [UI-28](Scripts/Local.md) |
| [Tests/SeatSessionTests.cs](../../../../Assets/SpellBrawl/Tests/SeatSessionTests.cs) | [NET-05](Scripts/Networking.md), [SRV-08](Scripts/Server.md) |
| [Tests/PlayMode/SettingsUiTests.cs](../../../../Assets/SpellBrawl/Tests/PlayMode/SettingsUiTests.cs) | [CORE-01](Scripts/Core.md), [GAL-02](Scripts/Galleries.md), [GAL-05](Scripts/Galleries.md), [GAL-06](Scripts/Galleries.md), [UI-01](Scripts/Local.md), [UI-02](Scripts/Local.md), [UI-03](Scripts/Local.md), [UI-04](Scripts/Local.md), [UI-05](Scripts/Local.md), [UI-15](Scripts/Local.md), [UI-17](Scripts/Local.md), [UI-18](Scripts/Local.md), [UI-19](Scripts/Local.md), [UI-21](Scripts/Local.md), [UI-22](Scripts/Local.md), [UI-23](Scripts/Local.md), [UI-27](Scripts/Local.md), [UI-29](Scripts/Local.md) |
| [Tests/SharingTests.cs](../../../../Assets/SpellBrawl/Tests/SharingTests.cs) | [SRV-02](Scripts/Server.md) |
| [Tests/SimulationRulesTests.cs](../../../../Assets/SpellBrawl/Tests/SimulationRulesTests.cs) | [CORE-04](Scripts/Core.md), [SIM-02](Scripts/Simulation.md), [SIM-07](Scripts/Simulation.md), [SIM-12](Scripts/Simulation.md), [SIM-13](Scripts/Simulation.md), [SIM-17](Scripts/Simulation.md), [SIM-19](Scripts/Simulation.md) |
| [Tests/PlayMode/SpellGalleryTests.cs](../../../../Assets/SpellBrawl/Tests/PlayMode/SpellGalleryTests.cs) | [GAL-01](Scripts/Galleries.md), [UI-26](Scripts/Local.md), [UI-27](Scripts/Local.md) |
| [Tests/SpellVisualTests.cs](../../../../Assets/SpellBrawl/Tests/SpellVisualTests.cs) | [FX-03](Scripts/Effects.md), [FX-04](Scripts/Effects.md), [GAL-01](Scripts/Galleries.md) |
| [Tests/StatusEffectTests.cs](../../../../Assets/SpellBrawl/Tests/StatusEffectTests.cs) | [SIM-11](Scripts/Simulation.md), [SIM-21](Scripts/Simulation.md), [SIM-23](Scripts/Simulation.md), [SIM-24](Scripts/Simulation.md), [SIM-26](Scripts/Simulation.md), [SIM-27](Scripts/Simulation.md), [SIM-28](Scripts/Simulation.md) |
| [Tests/TouchControlsTests.cs](../../../../Assets/SpellBrawl/Tests/TouchControlsTests.cs) | [UI-14](Scripts/Local.md) |
| [Tests/TouchMenuLayoutTests.cs](../../../../Assets/SpellBrawl/Tests/TouchMenuLayoutTests.cs) | [UI-02](Scripts/Local.md), [UI-11](Scripts/Local.md), [UI-18](Scripts/Local.md) |
| [Tests/UnityServerTests.cs](../../../../Assets/SpellBrawl/Tests/UnityServerTests.cs) | [NET-08](Scripts/Networking.md), [ROOM-01](Scripts/Server.md), [ROOM-02](Scripts/Server.md), [ROOM-03](Scripts/Server.md), [ROOM-04](Scripts/Server.md), [ROOM-05](Scripts/Server.md), [ROOM-06](Scripts/Server.md), [ROOM-07](Scripts/Server.md), [ROOM-08](Scripts/Server.md), [ROOM-09](Scripts/Server.md), [ROOM-10](Scripts/Server.md), [SRV-03](Scripts/Server.md), [SRV-04](Scripts/Server.md), [SRV-05](Scripts/Server.md), [SRV-06](Scripts/Server.md), [SRV-07](Scripts/Server.md), [STAT-06](Scripts/Statistics.md), [UI-05](Scripts/Local.md) |
| [Tests/VisualPrefabTests.cs](../../../../Assets/SpellBrawl/Tests/VisualPrefabTests.cs) | [ENV-01](Scripts/Environment.md), [ENV-02](Scripts/Environment.md), [FX-05](Scripts/Effects.md), [REL-07](Editor.md) |

## Требуют ручной проверки

- [CORE-02](Scripts/Core.md) — При первом запуске параметр lang=en или lang=ru задаёт язык только при отсутствии сохранённого выбора. Тестовый режим testing=1 действует лишь на loopback.
- [SRV-01](Scripts/Server.md) — DedicatedServer поднимает Unity Transport на 7777 и локальный HTTP на 4174 по умолчанию. Поддержаны -gamePort, -httpPort, -listenAll, -publicOrigin, -webRoot и -roomData. Нулевой HTTP-порт отключает WebHost. Оба транспорта обращаются к одному владельцу комнаты. Пределы реализации — 256 соединений, 180 сообщений в секунду на соединение и 128 параллельных HTTP-запросов.
- [SIM-08](Scripts/Simulation.md) — Команда игрока не управляет ботом, мёртвым или отсутствующим участником. Ограничить длину движения единицей. При нулевом направлении сохранить прошлый прицел. Нулевая дальность даёт 14 м, остальные ограничить 1…36 м.
- [SIM-16](Scripts/Simulation.md) — На isles вне суши и мостов при высоте ≤ 0 действует лава даже внутри круга. Для ruins учитывать 12 колонн, высоту, преграды для выстрелов, скольжение и обход ботом. Эти варианты доступны модели и экспериментам, обычное лобби их не предлагает.
- [SIM-18](Scripts/Simulation.md) — Применение требует существующий активный слот 0…4, готовность и разрешение действия. При отсутствии цели swap, chain или tether и при пустой группе shuffle отменить применение до расхода перезарядки.
- [SIM-22](Scripts/Simulation.md) — Убийство приносит одно очко атакующему. При смерти от среды последняя сохранённая атрибуция действует строго до истечения пяти секунд. После смерти обычные команды не принимаются.
- [REL-04](Editor.md) — Выделенная сборка Linux x64 и локальный macOS-сервер используют только Scenes/Server/DedicatedServer.unity. После смены версии пересобрать веб-клиент и сервер из одной ревизии и выполнить Validate до упаковки.
- [REL-05](Editor.md) — Раздельно упаковывать сайт, itch.io и исходники проекта. Для itch.io проверять состав, уникальность и непустоту файлов, относительные ссылки и отсутствие базового URL. Архив исходников сохраняет версию выпуска.
- [REL-06](Editor.md) — В редакторе доступны проверки Web, двух вкладок и Relay в Chromium с настоящим вводом. При проверке ссылки дождаться лобби без кликов у гостя, после перезагрузки сверить идентификатор игрока и код комнаты. Сохранять результаты в Logs/Smoke. Прогон JS-мостов отдельно не проверяет сборку.
