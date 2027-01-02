using System.Reflection;

namespace EnbNext.Net7.Tests;

/// <summary>Each of Next's own things, and by which tests the client holds it. What stands in <see cref="Open"/> is not there yet, whole or in part; it stands there by name.</summary>
public sealed class NextOwnListTests
{
    // An entry, and its tests: a class, or a class and its test.
    private const string Held = """
        S01 EnbHostLoginTests.AnotherServerIsAnotherServer EnbHostLoginTests.TheStatusIsWhatTheLastQuestionSays
        S02 EnbHostLoginTests.ALoginIsRemembered EnbHostLoginTests.AnAccountIsForgotten
        S03 EnbHostImportTests.TheAccountsOfTheSiteComeIntoTheList
        S04 EnbHostGroupsTests.TheGroupsOfTheServer EnbHostGroupsTests.AGroupIsStarted
        S05 EnbLoginInterfaceTests
        S06 EnbLoginInterfaceTests
        S07 EnbShardInterfaceTests
        S08 EnbShardInterfaceTests
        S09 EnbClassInterfaceTests.All_nine_classes_can_be_made
        S10 EnbHostProgramTests.TheFoldersAreAskedFor
        S11 NextLabelsTests.TheLabelsAreAsToday NextLabelsTests.TheClientItselfDoesIt
        S12 NextLabelsTests.AWreckIsNotSeen NextLabelsTests.WhatBurnsAtAWreckGoesWithIt
        S13 NextWaypointTests.TheArrowIsTodays NextWaypointTests.ItIsDraggedAndEndsWithARightClick
        S14 NextPanelsTests.WhichAreFollowed NextPanelsTests.AClickPointsTheArrow NextClicksTests.AMissionIsTracked
        S15 NextDamageMeterTests.WhatIsCounted NextDamageMeterTests.TheWholeCrew
        S16 NextModernLootTests.AllIsTakenOneAfterTheOther NextPanelsKeysTests.LootAllInTheOriginalWindow
        S17 NextKeysTests.TheyHaveTodaysKeys
        S18 NextModernMenuTests.ATooltipIsTodays NextLayoutEditorTests.TheFixedTooltipsGoWithTheirPart
        S19 NextRoutesTests.TheWayIsTodaysBetweenAllSectorsOfTheInstalledGalaxy NextModernGalaxyTests.TheMouseMovesThePlanAsToday
        S20 NextRoutesTests.StandingAndWormholesAreTodays NextMultiboxTravelTests.SmugglersRunIsForAllOrNone
        S21 NextWormholeTests.ARouteThroughTheOwnWormhole
        S22 NextTogetherTests.ARouteOverThreeGatesTogether NextTogetherTests.WhoStopsTheWarpEndsTheRoute NextAutopilotTests.AFlightOverTwoGates NextAutopilotTests.ThePlayerTakesTheShip
        S23 NextMapMarkerTests.TheMarksAreWhereTheyAreToday
        S24 NextMapMarkerTests.AClickDoesWhatItDoesToday NextMapMarkerTests.TheDialogIsTodays NextClicksTests.AMarkerIsAdded
        S25 EnbOwnThingsTests.AnotherSessionHasItsOwn
        S26 NextStationWalkTests.FreeMovementIsTodays NextStationWalkTests.TheMouseTurnsTheView
        S27 EnbGameMasterWindowTests
        S28 EnbStationPlayerMenuTests.AClickBesideItOrEscapeClosesIt EnbSymbolChatTests.A_press_beside_a_small_menu_is_for_it_alone
        S30 NextModernFramesTests.ThePlayerHasHisBarsHisNameAndHisLevel NextModernFramesTests.TheTargetHasItsBarsItsWordsAndItsButtons
        S31 NextModernFramesTests.TheGroupIsAsToday
        S32 NextModernActionBarTests.EachPlaceLooksAsToday NextModernActionBarTests.AClickUsesWhatLiesThere NextModernFramesTests.TheEngineStandsBesideTheBar
        S33 NextModernFramesTests.TheSmallButtonsStandInTheCorner NextOwnScreenTests.EachSmallButtonOpensItsWindow
        S34 NextModernFramesTests.TheLightOfTheConnectionSaysHowItIs
        S35 NextModernMenuTests.TheMenuShowsAndDoesWhatTodaysDoes
        S36 NextModernDetailsTests.AnItemIsWhatItIsToday NextModernDetailsTests.ASkillAndAnAbilityAreWhatTheyAreToday
        S37 NextModernFramesTests.TheCardSaysWhatThePlayerDidForIt
        S38 NextModernInventoryTests.TheHoldLooksAsTodays NextModernInventoryTests.TheSameClicksAndDragsDoTheSame
        S39 NextModernEquipmentTests.TheEquipmentLooksAsTodays NextModernEquipmentTests.ALoadedWeaponBringsItsAmmunitionAlong
        S40 NextModernSkillsTests.TheSkillsLookAsTodays NextModernSkillsTests.TheSameClicksOnTheSkillsDoTheSame NextSkillDragTests.AnAbilityIsDraggedOntoTheActionBar
        S41 NextModernSkillsTests.TheMissionsLookAsTodays NextModernSkillsTests.TheSameClicksOnTheMissionsDoTheSame
        S42 NextModernFactionsTests.TheFactionsLookAsTodays NextSkillDragTests.TheMenuOfTheTargetShowsItsFaction
        S43 NextModernFactionsTests.TheCommandsLookAsTodays
        S44 NextModernSocialTests.TheFriendsAreAsToday NextModernSocialTests.TheGuildIsAsToday NextModernSocialTests.TheGroupFinderIsAsToday
        S45 NextModernLogTests.TheLogIsAsToday
        S46 NextModernOptionsWindowTests.EachCategoryIsAsToday
        S47 NextModernLocalTests.TheObjectsRoundTheShipAreAsToday NextModernLocalTests.AClickDoesWhatItDoesToday
        S48 NextModernCatalogueTests.ItIsAsToday NextCatalogueAndMusicProgramTests.TheCatalogueOpensWithItsItems
        S49 NextModernLogTests.TheWikiIsAsToday NextSkillDragTests.TheMenuHelpOpensThePagesOfNet7
        S50 NextModernMusicTests.ItIsAsToday NextModernMusicTests.TheSameClicksDoTheSame
        S51 NextModernMapTests.TheSectorMapIsAsToday NextModernGalaxyTests.TheGalaxyIsAsToday
        S52 NextModernStationMapTests.ItIsAsToday NextModernStationMapTests.AClickWalksThere
        S53 NextModernLaboratoryTests.RefiningIsAsToday NextModernTerminalTests.TheJobsAreAsToday
        S54 NextModernVendorTests.TheVendorLooksAsTodays NextModernVaultTests.TheVaultLooksAsTodays NextModernTalkTests.TheTalkLooksAsTodays NextModernTalkTests.TheRescueIsAsTodays NextModernTradeTests.TheTradeLooksAsTodays NextModernLootTests.WhatIsFoundLooksAsTodays NextModernLootTests.WhatAnotherClientMinesLooksAndDoesAsToday NextModernQuitTests.ItIsAsToday
        S55 NextGroupLaunchTests.ItLooksAsTodays NextGroupLaunchTests.EachClickIsTodays NextClicksTests.MyCharactersAreFolded EnbHostGroupsTests.AGroupIsTakenUpInTheGame
        S56 NextModernLocalTests.WhoAttacksBlinksAndAQuietFrameMakesNothing NextDamageNamesTests.TheNameOfWhoHitStandsUnderTheFirstNumber
        S57 NextLabelsTests.IconsAndTheStripGoAsToday
        S58 NextModernFramesTests.AClickDoesWhatItDoesToday
        S59 NextModernWindowsTests.AWindowStandsWhereThePlayerLeftIt NextModernWindowsTests.TheGripMakesItLargerAndItsCornerStays
        S60 NextChatHidesTests.EscapeLetsGoOfTheTargetBeforeTheMenuComes
        S61 NextLayoutEditorTests NextLayoutFilesTests NextClassicLayoutTests
        S62 NextDisplayScopeTests.TheChoicesOfThePages
        S63 EnbHostWindowTests.APastedTextHasOnlyWhatABoxTakes
        S64 NextModernVaultTests.TheVaultLooksAsTodays
        S65 NextModernVendorTests.TheVendorLooksAsTodays
        S66 NextModernVendorTests.TheSameClicksOnTheVendorDoTheSame
        S67 EnbTargetingTests.StrictlyEachKindIsByItself EnbTargetingTests.StrictlyTheNextIsNeverTheAsteroidThatIsJustMinedOut EnbStrictTargetingRecordedTests
        S68 EnbTradeWindowTests.AClickWithAKeyPutsItIntoTheTrade NextModernTradeTests.AClickWithAKeyPutsItIntoTheTrade
        S69 EnbWarpTunnelTests
        S70 NextModernLogTests.TheDatabaseHasAWindow NextSkillDragTests.TheMenuHelpOpensThePagesOfNet7
        S71 NextUnderWindowsTests.TheNumbersOfTheDamageLieUnderTheWindows NextDamageNamesTests.InTheClientTheyGoWithTheShip
        K01 NextKeysTests.TheyHaveTodaysKeys NextKeysTests.TheyAreSavedAsToday
        K02 NextKeysTests.TheyHaveTodaysKeys
        K03 EnbHostMessagesTests.ThePointerIsShownWhereRetailShowsItAndNeverLocked
        K04 EnbHostFrontTests.WhatIsHeldIsLetGo EnbHostMessagesTests.WithoutTheFrontEverythingIsLetGo
        K05 NextModernWindowsTests.AScrollBarIsDraggedAndClicked
        K06 EnbHostWindowTests.NextsOwnKeysAreNotTheClients
        C01 NextReconnectTests.TheSameCharacterComesInAgain
        C02 NextReportsTests.AskedForItRecordsThirtySecondsFirst
        C03 EnbChatCommandTests.TheCounterOfFramesByTheInterface
        C04 EnbChatCommandTests.WhatAShipCanDoIsNotForAStation
        C05 EnbHostProgramTests.ReconnectIsPluggedIn NextWaypointTests.WaySetsTheWaypointAndIsNotSent
        C06 NextWaypointTests.WaySetsTheWaypointAndIsNotSent NextWaypointTests.TheSampleIsTodays
        C10 EnbModernChatStoreTests NextModernChatTests.TheMenuOfATabChangesItAsToday
        C11 NextModernChatTests.TheSameGameGivesTheSameWindows
        C12 EnbModernChatStoreTests
        C13 EnbModernChatStoreTests
        C14 EnbModernChatStoreTests
        C15 EnbModernChatStoreTests
        C16 EnbOwnThingsTests.TheWindowsComeAndGoWithTheInterface
        C17 EnbModernChatStoreTests.What_the_client_says_has_its_name_and_channel
        C18 NextModernChatTests.ScrolledBackTheOldestLineStopsAtTheTop
        C19 NextReportsTests.WithLinksAClickSendsItOnce NextModernChatTests.ALineCanBeALinkOnce
        C20 NextSkillDragTests.TheMenuHelpSendsAReport
        C21 EnbModernChatStoreTests
        C22 EnbHostFrontTests.HePastesIntoTheChat NextTypingTests.EachLineOfNextsWindowsIsTypedIn EnbHostLoginTests.HePastesHisNameAndHisPassword
        M01 NextMultiboxTests.SixClientsOfOnePlayer
        M02 EnbHostGroupsTests.AGroupIsStarted NextGroupLaunchTests.ALaunchAndItsInvitations NextGroupLaunchTests.NobodyIsAskedTooEarly
        M03 NextTogetherTests.ARouteOverThreeGatesTogether NextMultiboxFocusTests.OneIsBigAndTheOthersChangeWithIt NextMultiboxMenuTests.EachHoldsAndIsInHisFile
        M04 NextMultiboxFollowTests.TheTargetAndTheWeapons NextMultiboxTests.SixClientsOfOnePlayer
        M05 NextMultiboxFollowTests.TheOthersGoInFirst NextMultiboxStationTests.TheyGoWithTheLeader
        M06 NextMultiboxTravelTests.ThroughTheWormholeAndTogetherAgain
        M07 NextMultiboxStationTests.HeWalksBehindTheLeader NextMultiboxStationTests.WhoDocksTogetherStandsTogether
        M08 NextTogetherTests.AfterTheLoginTheLeaderMakesTheFormation NextMultiboxTravelTests.TheFormationAfterTheLaunch NextFormationTests.OneThatIsLeftOutIsMended
        M09 NextMultiboxSharedTests.TheLeaderSeesWhatAnotherKnowsOfTheAsteroid NextMultiboxSharedTests.WhatTheLeaderAsksForIsDoneThereWithItsOwnButtons NextModernFramesTests.AnotherClientOfHisHarvestsTheAsteroid
        M10 NextMultiboxShortcutsTests.APressIsMadeThere NextMultiboxShortcutsTests.TheCirclesArePutAndKept
        M11 NextMultiboxSharedTests.TheReactorsOfHisOwn NextModernFramesTests.HisOwnHaveTheirReactorToo
        M12 NextTogetherTests.TheOthersJoinWhatTheLeaderMakes NextTogetherTests.WhoWarpsAsksWhenItHasEnded NextTogetherTests.AnnComesFromAnotherSectorAndThenHeMakesTheFormation NextFormationTests.TheOptionsDoWhatTheySay NextFormationTests.TradesAsToday
        M13 NextSharedPresenceTests
        M14 NextMultiboxTests.SixClientsOfOnePlayer
        M15 NextGroupLaunchTests.AGroupIsTakenUpInTheGame NextMultiboxMenuTests.EachPressIsTodays
        G01 NextDisplayPagesTests.TheSizeAndWhoseItIs NextDisplayScopeTests.HisOwnComesAndGoesWithHim
        G02 EnbHostLoopTests.BetterGraphicsAndThePagesComeAlongToAnotherCard NextGraphicsTests
        G03 EnbHostTexturePackTests.APackIsReadAgainInPlayAndGoesAgain NextDisplayScopeTests.APackThatIsNotThere
        G04 EnbHostWindowTests.AnotherCardIsTakenInPlay
        G05 EnbHostLoopTests.ALostCardComesBack
        G06 EnbHostWindowTests.TheBackgroundHasItsOwnPaceAndNoOther
        G08 NextShipEnginesTests
        A01 NextMusicTests.AChosenPiecePlays NextMusicTests.TheRacesThePlayerWants NextMusicTests.ThePlayersOwnFiles
        A02 EnbHostSoundTests.BehindAnotherWindowItIsQuietWhenThePlayerWantsItSo NextOptionsTests.TheSoundInTheBackground
        A03 NextOwnVoicesTests.TheProgramSpeaksForTheThreeClassesRetailHasNoVoiceFor
        F01 NextSharedSettingsTests.EachSectionIsSetAndTaken NextOldSettingsTests.TwoClientsChangeOptionsAtOnce NextMultiboxTests.SixClientsOfOnePlayer
        F02 NextOptionsTests.APageIsTodays NextOptionsTests.InTheWholeClient
        F03 EnbHostFilesTests.NothingOfNextsGoesIntoTheOptions EnbHostFilesTests.RetailKnowsEveryOptionThatIsWritten
        F04 EnbHostFilesTests.TheEndOfTheClientComesWhileTheWriterWrites EnbWholeFileTests
        F05 EnbHostProgramTests.TheArgumentsLeadIntoTheGame
        F06 EnbHostFaultTests.AFaultCostsOneTurnAndTheTasksGoOn EnbHostLoopTests.WhenEveryTurnFailsTheLoginComes
        F07 EnbCrashFileTests EnbHostDumpTests.WithoutLogsNothingIsStartedAndNothingIsLeft
        F08 NextReportsTests.AFreezeIsOfferedAndSentWhenThePlayerSaysSo NextReportsTests.WhatCannotBeSentWaitsForTheNextStart
        F09 NextPresenceTests.WhereAndWhoAndSinceWhen NextPresenceTests.TheNameOnlyWhenThePlayerWantsIt
        F10 EnbHostPagesTests.RetailsPagesAreThoseOfWhoPlays EnbHostPagesTests.TheWikiHasItsPages
        F11 EnbShardInterfaceTests
        F12 EnbLoginTaskTests
        F14 EnbHostProgramTests.TheFilmOfTheStart
        F15 EnbHostFilesTests.ShortcutsThatWereHeldAtTheStartAreAllThereWhenOneIsMoved
        F16 EnbOwnFileTests.WhatWasNeverReadIsNeverWrittenAsAWhole
        """;

    // What is missing.
    private const string Open = """
        F13 a script with films of the player's own
        G07 Linux
        """;

    private static IEnumerable<string[]> Lines(string table) => table.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(static l => l.Split(' '));

    /// <summary>None of the tests of the list is only a name.</summary>
    [Fact]
    public void EachTestOfTheListIsThere()
    {
        var classes = typeof(NextOwnListTests).Assembly.GetTypes().Where(static t => t.Namespace == typeof(NextOwnListTests).Namespace && !t.IsNested).ToDictionary(static t => t.Name);
        var missing = new List<string>();
        foreach (string[] line in Lines(Held))
        {
            Assert.True(line.Length > 1, line[0]);
            foreach (string test in line[1..])
            {
                string[] name = test.Split('.');
                var tests = classes.TryGetValue(name[0], out var type) ? type.GetMethods().Where(static m => m.GetCustomAttribute<FactAttribute>() is { Skip: null }).Select(static m => m.Name).ToArray() : [];
                if (tests.Length == 0 || name.Length == 2 && !tests.Contains(name[1])) missing.Add(line[0] + " " + test);
            }
        }

        Assert.Empty(missing);
        Assert.Equal(Lines(Held).Count(), Lines(Held).Select(static l => l[0]).Distinct().Count());
    }

    /// <summary>What stands open is held by no test, and stands there once.</summary>
    [Fact]
    public void WhatIsOpenIsNotHeld()
    {
        string[] open = [.. Lines(Open).Select(static l => l[0])];
        Assert.Equal(open.Length, open.Distinct().Count());
        Assert.Empty(open.Intersect(Lines(Held).Select(static l => l[0])));
    }
}
