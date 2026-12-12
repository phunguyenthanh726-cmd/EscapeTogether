using EscapeTogether.Server.Game;
using EscapeTogether.Shared.DTOs;
using EscapeTogether.Shared.Enums;
using EscapeTogether.Shared.Protocol;
using EscapeTogether.Tests.TestHelpers;

namespace EscapeTogether.Tests;

public sealed class EndToEndGameplayTests
{
    private static async Task<(TcpTestClient Sci, TcpTestClient Op, string RoomCode)> StartTwoPlayerMatchAsync(
        TestServerHost host,
        string sciUser,
        string opUser)
    {
        TcpTestClient sci = await host.ConnectClientAsync();
        TcpTestClient op = await host.ConnectClientAsync();

        await sci.SendRequestAsync<RegisterRequest, RegisterResponse>(MessageTypes.RegisterRequest,
            new RegisterRequest { Username = sciUser, Password = "Password123" });
        await sci.SendRequestAsync<LoginRequest, LoginResponse>(MessageTypes.LoginRequest,
            new LoginRequest { Username = sciUser, Password = "Password123" });

        await op.SendRequestAsync<RegisterRequest, RegisterResponse>(MessageTypes.RegisterRequest,
            new RegisterRequest { Username = opUser, Password = "Password123" });
        await op.SendRequestAsync<LoginRequest, LoginResponse>(MessageTypes.LoginRequest,
            new LoginRequest { Username = opUser, Password = "Password123" });

        CreateRoomResponse created = await sci.SendRequestAsync<CreateRoomRequest, CreateRoomResponse>(
            MessageTypes.CreateRoomRequest, new CreateRoomRequest());
        string code = created.Room!.RoomCode;

        await op.SendRequestAsync<JoinRoomRequest, JoinRoomResponse>(
            MessageTypes.JoinRoomRequest, new JoinRoomRequest { RoomCode = code });

        await sci.SendRequestAsync<SetReadyRequest, SetReadyResponse>(MessageTypes.SetReadyRequest, new SetReadyRequest { IsReady = true });
        await op.SendRequestAsync<SetReadyRequest, SetReadyResponse>(MessageTypes.SetReadyRequest, new SetReadyRequest { IsReady = true });

        StartGameResponse started = await sci.SendRequestAsync<StartGameRequest, StartGameResponse>(
            MessageTypes.StartGameRequest, new StartGameRequest());
        Assert.True(started.Success);

        MessageEnvelope? sciStart = await sci.WaitForEventAsync(MessageTypes.GameStarted, 3000);
        MessageEnvelope? opStart = await op.WaitForEventAsync(MessageTypes.GameStarted, 3000);
        Assert.NotNull(sciStart);
        Assert.NotNull(opStart);

        GameStateSnapshotDto sciSnap = sciStart!.DeserializePayload<GameStateSnapshotDto>()!;
        GameStateSnapshotDto opSnap = opStart!.DeserializePayload<GameStateSnapshotDto>()!;
        Assert.Equal(PlayerRole.Scientist, sciSnap.YourRole);
        Assert.Equal(PlayerRole.Operator, opSnap.YourRole);

        return (sci, op, code);
    }

    [Fact]
    public async Task Complete7PuzzleCooperativeWalkthrough_EnforcesSecurityAndPersistsVictoryHistory()
    {
        await using TestServerHost host = await TestServerHost.StartNewAsync();
        (TcpTestClient sci, TcpTestClient op, string roomCode) = await StartTwoPlayerMatchAsync(host, "e2e_sci", "e2e_op");

        await using (sci)
        await using (op)
        {
            // 1. Verify strict private clue isolation between rooms
            InteractObjectResponse sciTriesOpObj = await sci.SendRequestAsync<InteractObjectRequest, InteractObjectResponse>(
                MessageTypes.InteractObjectRequest, new InteractObjectRequest { ObjectId = LabContentCatalog.ObjOpDecodingLedger });
            Assert.False(sciTriesOpObj.Success);

            InteractObjectResponse opTriesSciObj = await op.SendRequestAsync<InteractObjectRequest, InteractObjectResponse>(
                MessageTypes.InteractObjectRequest, new InteractObjectRequest { ObjectId = LabContentCatalog.ObjSciSymbolBoard });
            Assert.False(opTriesSciObj.Success);

            // Both can inspect their own clues
            InteractObjectResponse sciGlyphs = await sci.SendRequestAsync<InteractObjectRequest, InteractObjectResponse>(
                MessageTypes.InteractObjectRequest, new InteractObjectRequest { ObjectId = LabContentCatalog.ObjSciSymbolBoard });
            Assert.True(sciGlyphs.Success);
            Assert.Contains("▲", sciGlyphs.ClueText);

            InteractObjectResponse opLedger = await op.SendRequestAsync<InteractObjectRequest, InteractObjectResponse>(
                MessageTypes.InteractObjectRequest, new InteractObjectRequest { ObjectId = LabContentCatalog.ObjOpDecodingLedger });
            Assert.True(opLedger.Success);
            Assert.Contains("= 4", opLedger.ClueText);

            // 2. Verify prerequisite bypass rejection (cannot solve P3, P4, P7 at match start)
            SubmitPuzzleResponse bypassP3 = await sci.SendRequestAsync<SubmitPuzzleRequest, SubmitPuzzleResponse>(
                MessageTypes.SubmitPuzzleRequest, new SubmitPuzzleRequest { PuzzleId = LabContentCatalog.Puzzle3ChemicalFormula, Answer = "B3-R1-Y4" });
            Assert.False(bypassP3.Success);

            SubmitPuzzleResponse bypassP7 = await sci.SendRequestAsync<SubmitPuzzleRequest, SubmitPuzzleResponse>(
                MessageTypes.SubmitPuzzleRequest, new SubmitPuzzleRequest { PuzzleId = LabContentCatalog.Puzzle7FinalEscape, Answer = "OMEGA-72" });
            Assert.False(bypassP7.Success);

            // 3. Test Hint System (progressive hint 1 does NOT solve puzzle)
            RequestHintResponse hint1 = await sci.SendRequestAsync<RequestHintRequest, RequestHintResponse>(
                MessageTypes.RequestHintRequest, new RequestHintRequest { PuzzleId = LabContentCatalog.Puzzle1SymbolDecoder });
            Assert.True(hint1.Success);
            Assert.Equal(1, hint1.HintLevel);
            Assert.Equal(1, hint1.TotalHintsUsed);

            // 4. Test wrong answer rejection on Puzzle 1
            SubmitPuzzleResponse wrongP1 = await sci.SendRequestAsync<SubmitPuzzleRequest, SubmitPuzzleResponse>(
                MessageTypes.SubmitPuzzleRequest, new SubmitPuzzleRequest { PuzzleId = LabContentCatalog.Puzzle1SymbolDecoder, Answer = "9999" });
            Assert.True(wrongP1.Success);
            Assert.False(wrongP1.IsCorrect);

            // 5. Solve Puzzle 1 & Puzzle 2 CONCURRENTLY (testing thread-safety & inventory prerequisites)
            // First verify Puzzle 2 requires fuse installed
            SubmitPuzzleResponse p2NoFuse = await op.SendRequestAsync<SubmitPuzzleRequest, SubmitPuzzleResponse>(
                MessageTypes.SubmitPuzzleRequest, new SubmitPuzzleRequest { PuzzleId = LabContentCatalog.Puzzle2PowerRestoration, Answer = "1011" });
            Assert.False(p2NoFuse.Success);

            // Operator collects fuse & verifies duplicate collect rejected
            CollectItemResponse fuseCol = await op.SendRequestAsync<CollectItemRequest, CollectItemResponse>(
                MessageTypes.CollectItemRequest, new CollectItemRequest { ObjectId = LabContentCatalog.ObjOpFuseDrawer });
            Assert.True(fuseCol.Success);
            Assert.Equal(LabContentCatalog.ItemSpareFuse, fuseCol.CollectedItem?.Id);

            CollectItemResponse dupFuse = await op.SendRequestAsync<CollectItemRequest, CollectItemResponse>(
                MessageTypes.CollectItemRequest, new CollectItemRequest { ObjectId = LabContentCatalog.ObjOpFuseDrawer });
            Assert.False(dupFuse.Success);

            // Unauthorized item use on wrong object rejected
            UseItemResponse wrongTarget = await op.SendRequestAsync<UseItemRequest, UseItemResponse>(
                MessageTypes.UseItemRequest, new UseItemRequest { ItemId = LabContentCatalog.ItemSpareFuse, TargetObjectId = LabContentCatalog.ObjOpVaultPlaque });
            Assert.False(wrongTarget.Success);

            // Valid fuse installation consumes item
            UseItemResponse useFuse = await op.SendRequestAsync<UseItemRequest, UseItemResponse>(
                MessageTypes.UseItemRequest, new UseItemRequest { ItemId = LabContentCatalog.ItemSpareFuse, TargetObjectId = LabContentCatalog.ObjOpBreakerPanel });
            Assert.True(useFuse.Success);
            Assert.True(useFuse.ItemConsumed);

            // Submit Puzzle 1 (Scientist) and Puzzle 2 (Operator) concurrently!
            Task<SubmitPuzzleResponse> p1Task = sci.SendRequestAsync<SubmitPuzzleRequest, SubmitPuzzleResponse>(
                MessageTypes.SubmitPuzzleRequest, new SubmitPuzzleRequest { PuzzleId = LabContentCatalog.Puzzle1SymbolDecoder, Answer = "4179" });
            Task<SubmitPuzzleResponse> p2Task = op.SendRequestAsync<SubmitPuzzleRequest, SubmitPuzzleResponse>(
                MessageTypes.SubmitPuzzleRequest, new SubmitPuzzleRequest { PuzzleId = LabContentCatalog.Puzzle2PowerRestoration, Answer = "1011" });

            SubmitPuzzleResponse[] p12 = await Task.WhenAll(p1Task, p2Task);
            Assert.All(p12, r => { Assert.True(r.Success); Assert.True(r.IsCorrect); Assert.True(r.PuzzleCompleted); });

            // Verify cross-room unlocks from P1 & P2
            InteractObjectResponse opFormula = await op.SendRequestAsync<InteractObjectRequest, InteractObjectResponse>(
                MessageTypes.InteractObjectRequest, new InteractObjectRequest { ObjectId = LabContentCatalog.ObjOpFormulaManual });
            Assert.False(opFormula.IsLocked);
            Assert.Contains("Azure", opFormula.ClueText);

            InteractObjectResponse sciMonitor = await sci.SendRequestAsync<InteractObjectRequest, InteractObjectResponse>(
                MessageTypes.InteractObjectRequest, new InteractObjectRequest { ObjectId = LabContentCatalog.ObjSciLabMonitor });
            Assert.False(sciMonitor.IsLocked);
            Assert.Contains("HELIX", sciMonitor.ClueText);

            // 6. Puzzle 3 (Chemical Formula): Collect catalyst vial -> use on chemistry bench -> submit B3-R1-Y4
            CollectItemResponse vialCol = await sci.SendRequestAsync<CollectItemRequest, CollectItemResponse>(
                MessageTypes.CollectItemRequest, new CollectItemRequest { ObjectId = LabContentCatalog.ObjSciSpecimenCabinet });
            Assert.True(vialCol.Success);

            UseItemResponse useVial = await sci.SendRequestAsync<UseItemRequest, UseItemResponse>(
                MessageTypes.UseItemRequest, new UseItemRequest { ItemId = LabContentCatalog.ItemCatalystVial, TargetObjectId = LabContentCatalog.ObjSciChemistryBench });
            Assert.True(useVial.Success);

            SubmitPuzzleResponse p3Res = await sci.SendRequestAsync<SubmitPuzzleRequest, SubmitPuzzleResponse>(
                MessageTypes.SubmitPuzzleRequest, new SubmitPuzzleRequest { PuzzleId = LabContentCatalog.Puzzle3ChemicalFormula, Answer = "B3-R1-Y4" });
            Assert.True(p3Res.IsCorrect && p3Res.PuzzleCompleted);

            // 7. Puzzle 4 (Security Password): Operator submits HELIX-1984-X9
            SubmitPuzzleResponse p4Res = await op.SendRequestAsync<SubmitPuzzleRequest, SubmitPuzzleResponse>(
                MessageTypes.SubmitPuzzleRequest, new SubmitPuzzleRequest { PuzzleId = LabContentCatalog.Puzzle4SecurityPassword, Answer = "HELIX-1984-X9" });
            Assert.True(p4Res.IsCorrect && p4Res.PuzzleCompleted);

            // 8. Puzzle 5 (Frequency Signal): Operator submits 108.5-DELTA -> receives Alpha Override Chip (OMEGA-72)
            SubmitPuzzleResponse p5Res = await op.SendRequestAsync<SubmitPuzzleRequest, SubmitPuzzleResponse>(
                MessageTypes.SubmitPuzzleRequest, new SubmitPuzzleRequest { PuzzleId = LabContentCatalog.Puzzle5FrequencySignal, Answer = "108.5-DELTA" });
            Assert.True(p5Res.IsCorrect && p5Res.PuzzleCompleted);

            InspectItemResponse alphaInspect = await op.SendRequestAsync<InspectItemRequest, InspectItemResponse>(
                MessageTypes.InspectItemRequest, new InspectItemRequest { ItemId = LabContentCatalog.ItemOverrideAlpha });
            Assert.True(alphaInspect.Success);
            Assert.Contains("OMEGA-72", alphaInspect.Item!.InspectionText);

            // 9. Puzzle 6 (Secret Experiment): Operator collects keycard -> uses on archive -> Scientist submits NOVA-C09-0314
            SubmitPuzzleResponse p6BeforeArchive = await sci.SendRequestAsync<SubmitPuzzleRequest, SubmitPuzzleResponse>(
                MessageTypes.SubmitPuzzleRequest, new SubmitPuzzleRequest { PuzzleId = LabContentCatalog.Puzzle6SecretExperiment, Answer = "NOVA-C09-0314" });
            Assert.False(p6BeforeArchive.Success); // Must decrypt incident archive first!

            CollectItemResponse keycardCol = await op.SendRequestAsync<CollectItemRequest, CollectItemResponse>(
                MessageTypes.CollectItemRequest, new CollectItemRequest { ObjectId = LabContentCatalog.ObjOpClassifiedDrawer });
            Assert.True(keycardCol.Success);

            UseItemResponse decryptArchive = await op.SendRequestAsync<UseItemRequest, UseItemResponse>(
                MessageTypes.UseItemRequest, new UseItemRequest { ItemId = LabContentCatalog.ItemIncidentKeycard, TargetObjectId = LabContentCatalog.ObjOpIncidentArchive });
            Assert.True(decryptArchive.Success);
            Assert.Contains("NOVA", decryptArchive.RevealedClue);

            SubmitPuzzleResponse p6Res = await sci.SendRequestAsync<SubmitPuzzleRequest, SubmitPuzzleResponse>(
                MessageTypes.SubmitPuzzleRequest, new SubmitPuzzleRequest { PuzzleId = LabContentCatalog.Puzzle6SecretExperiment, Answer = "NOVA-C09-0314" });
            Assert.True(p6Res.IsCorrect && p6Res.PuzzleCompleted);

            InspectItemResponse betaInspect = await sci.SendRequestAsync<InspectItemRequest, InspectItemResponse>(
                MessageTypes.InspectItemRequest, new InspectItemRequest { ItemId = LabContentCatalog.ItemOverrideBeta });
            Assert.True(betaInspect.Success);
            Assert.Contains("SIGMA-48", betaInspect.Item!.InspectionText);

            // 10. Puzzle 7 (Final Escape): Dual cooperative confirmation!
            // Scientist submits Operator's Alpha code (OMEGA-72) -> partial confirmation only
            SubmitPuzzleResponse p7Sci = await sci.SendRequestAsync<SubmitPuzzleRequest, SubmitPuzzleResponse>(
                MessageTypes.SubmitPuzzleRequest, new SubmitPuzzleRequest { PuzzleId = LabContentCatalog.Puzzle7FinalEscape, Answer = "OMEGA-72" });
            Assert.True(p7Sci.Success && p7Sci.IsCorrect);
            Assert.False(p7Sci.PuzzleCompleted); // Operator hasn't confirmed yet!

            // Operator submits Scientist's Beta code (SIGMA-48) -> VICTORY!
            SubmitPuzzleResponse p7Op = await op.SendRequestAsync<SubmitPuzzleRequest, SubmitPuzzleResponse>(
                MessageTypes.SubmitPuzzleRequest, new SubmitPuzzleRequest { PuzzleId = LabContentCatalog.Puzzle7FinalEscape, Answer = "SIGMA-48" });
            Assert.True(p7Op.Success && p7Op.IsCorrect && p7Op.PuzzleCompleted);

            MessageEnvelope? sciWin = await sci.WaitForEventAsync(MessageTypes.GameEnded, 3000);
            MessageEnvelope? opWin = await op.WaitForEventAsync(MessageTypes.GameEnded, 3000);
            Assert.NotNull(sciWin);
            Assert.NotNull(opWin);

            GameEndedEvent winData = sciWin!.DeserializePayload<GameEndedEvent>()!;
            Assert.Equal(MatchResult.Won, winData.Result);
            Assert.Equal(7, winData.SolvedPuzzleCount);
            Assert.Equal(1, winData.HintCount);

            // 11. Actions after match ends are rejected
            SubmitPuzzleResponse afterWin = await sci.SendRequestAsync<SubmitPuzzleRequest, SubmitPuzzleResponse>(
                MessageTypes.SubmitPuzzleRequest, new SubmitPuzzleRequest { PuzzleId = LabContentCatalog.Puzzle1SymbolDecoder, Answer = "4179" });
            Assert.False(afterWin.Success);

            // 12. Verify SQLite match history recorded ONCE for both users
            GetMatchHistoryResponse sciHistory = await sci.SendRequestAsync<GetMatchHistoryRequest, GetMatchHistoryResponse>(
                MessageTypes.GetMatchHistoryRequest, new GetMatchHistoryRequest());
            Assert.Single(sciHistory.Matches);
            Assert.Equal(roomCode, sciHistory.Matches[0].RoomCode);
            Assert.Equal(MatchResult.Won, sciHistory.Matches[0].Result);
            Assert.Equal(PlayerRole.Scientist, sciHistory.Matches[0].YourRole);
            Assert.Equal("e2e_op", sciHistory.Matches[0].PartnerUsername);
            Assert.Equal(7, sciHistory.Matches[0].SolvedPuzzleCount);
            Assert.Equal(1, sciHistory.Matches[0].HintCount);

            GetMatchHistoryResponse opHistory = await op.SendRequestAsync<GetMatchHistoryRequest, GetMatchHistoryResponse>(
                MessageTypes.GetMatchHistoryRequest, new GetMatchHistoryRequest());
            Assert.Single(opHistory.Matches);
            Assert.Equal(PlayerRole.Operator, opHistory.Matches[0].YourRole);
            Assert.Equal("e2e_sci", opHistory.Matches[0].PartnerUsername);

            // 13. Return to lobby works cleanly for rematch
            ReturnToLobbyResponse ret = await sci.SendRequestAsync<ReturnToLobbyRequest, ReturnToLobbyResponse>(
                MessageTypes.ReturnToLobbyRequest, new ReturnToLobbyRequest());
            Assert.True(ret.Success);
            Assert.Equal(RoomState.Waiting, ret.Room!.State);
        }
    }

    [Fact]
    public async Task TimerExpiration_TriggersDefeatAndPersistsLostMatchOnce()
    {
        await using TestServerHost host = await TestServerHost.StartNewAsync(gameDurationSeconds: 2, timerSyncIntervalSeconds: 1);
        (TcpTestClient sci, TcpTestClient op, _) = await StartTwoPlayerMatchAsync(host, "timer_sci", "timer_op");

        await using (sci)
        await using (op)
        {
            MessageEnvelope? sciLost = await sci.WaitForEventAsync(MessageTypes.GameEnded, 5000);
            MessageEnvelope? opLost = await op.WaitForEventAsync(MessageTypes.GameEnded, 5000);
            Assert.NotNull(sciLost);
            Assert.NotNull(opLost);

            GameEndedEvent lostData = sciLost!.DeserializePayload<GameEndedEvent>()!;
            Assert.Equal(MatchResult.Lost, lostData.Result);
            Assert.Equal(0, lostData.SolvedPuzzleCount);

            GetMatchHistoryResponse hist = await sci.SendRequestAsync<GetMatchHistoryRequest, GetMatchHistoryResponse>(
                MessageTypes.GetMatchHistoryRequest, new GetMatchHistoryRequest());
            Assert.Single(hist.Matches);
            Assert.Equal(MatchResult.Lost, hist.Matches[0].Result);
        }
    }

    [Fact]
    public async Task UnexpectedDisconnectionDuringMatch_AbortsSafelyAndNotifiesPartner()
    {
        await using TestServerHost host = await TestServerHost.StartNewAsync();
        (TcpTestClient sci, TcpTestClient op, _) = await StartTwoPlayerMatchAsync(host, "disc_sci", "disc_op");

        await using (sci)
        {
            // Abruptly drop Operator's TCP socket
            op.ForceDropConnection();
            await op.DisposeAsync();

            MessageEnvelope? discEvent = await sci.WaitForEventAsync(MessageTypes.PlayerDisconnected, 3000);
            MessageEnvelope? endEvent = await sci.WaitForEventAsync(MessageTypes.GameEnded, 3000);
            Assert.NotNull(discEvent);
            Assert.NotNull(endEvent);

            Assert.True(discEvent!.DeserializePayload<PlayerDisconnectedEvent>()!.MatchAborted);
            Assert.Equal(MatchResult.Aborted, endEvent!.DeserializePayload<GameEndedEvent>()!.Result);

            GetMatchHistoryResponse hist = await sci.SendRequestAsync<GetMatchHistoryRequest, GetMatchHistoryResponse>(
                MessageTypes.GetMatchHistoryRequest, new GetMatchHistoryRequest());
            Assert.Single(hist.Matches);
            Assert.Equal(MatchResult.Aborted, hist.Matches[0].Result);
        }
    }
}
