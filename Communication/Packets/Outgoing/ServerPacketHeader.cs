namespace Plus.Communication.Packets.Outgoing;

public static class ServerPacketHeader
{
    // Handshake
    public const uint SimplePollStartComposer = 194;
    public const uint SimplePollAnswerComposer = 1421;
    public const uint SimplePollAnswersComposer = 270;
    public const uint InitDiffieHandshakeComposer = 3382;
    public const uint SecretKeyComposer = 1375;
    public const uint AuthenticationOkComposer = 21;
    public const uint UserObjectComposer = 2536;
    public const uint UserPerksComposer = 2715;
    public const uint KickbackInfoComposer = 287;
    public const uint UserRightsComposer = 1191;
    public const uint GamePlayerValueComposer = 2658;
    public const uint GenericErrorComposer = 1425;
    public const uint ErrorReportComposer = 2708;
    public const uint DisconnectReasonComposer = 4000;
    public const uint SetUniqueIdComposer = 65511;
    public const uint AvailabilityStatusComposer = 1696;

    // Avatar
    public const uint WardrobeComposer = 517;
    public const uint UserNftWardrobeComposer = 3449;
    public const uint SelectedNftWardrobeOutfitComposer = 2527;

    // Collectibles hub
    public const uint CollectibleWalletAddressesComposer = 2915;
    public const uint CollectorScoreComposer = 3247;
    public const uint NftCollectionsComposer = 3379;
    public const uint NftCollectionBonusClaimResultComposer = 1768;
    public const uint NftCollectionRewardClaimResultComposer = 420;
    public const uint NftStoreOffersComposer = 737;
    public const uint NftStorePurchaseResultComposer = 822;
    public const uint CollectibleMintableItemTypesComposer = 2414;
    public const uint CollectibleMintingEnabledComposer = 60;
    public const uint MintCollectibleResultComposer = 1626;
    public const uint NftClaimsComposer = 590;
    public const uint NftClaimResultComposer = 615;
    public const uint EmeraldBalanceComposer = 1588;

    // Catalog
    public const uint CatalogIndexComposer = 1226;
    public const uint CatalogItemDiscountComposer = 2147;
    public const uint BuildersClubSubscriptionStatusComposer = 2188;
    public const uint BuildersClubFurniCountComposer = 2244;
    public const uint BuildersClubPlacementWarningComposer = 1293;
    public const uint PurchaseOKComposer = 3828;
    public const uint CatalogOfferComposer = 1849;
    public const uint CatalogPageComposer = 3595;
    public const uint CatalogUpdatedComposer = 2016;
    public const uint HabboClubOffersComposer = 1451;
    public const uint SellablePetBreedsComposer = 3219;
    public const uint GroupFurniConfigComposer = 973;
    public const uint PresentDeliverErrorComposer = 1890;

    // Quests
    public const uint QuestListComposer = 3447;
    public const uint QuestCompletedComposer = 2204;
    public const uint QuestAbortedComposer = 3357;
    public const uint QuestStartedComposer = 611;

    // Room Avatar
    public const uint ActionComposer = 340;
    public const uint SleepComposer = 20;
    public const uint DanceComposer = 2076;
    public const uint CarryObjectComposer = 1991;
    public const uint AvatarEffectComposer = 278;

    // Room Chat
    public const uint UserPurchasableChatStylesComposer = 399;
    public const uint UserPurchasableChatStyleChangedComposer = 129;
    public const uint ChatComposer = 2615;
    public const uint ShoutComposer = 1982;
    public const uint WhisperComposer = 3415;
    public const uint FloodControlComposer = 2635;
    public const uint UserTypingComposer = 604;

    // Room Engine
    public const uint UsersComposer = 392;
    public const uint FurnitureAliasesComposer = 802;
    public const uint ObjectAddComposer = 2131;
    public const uint ObjectsComposer = 529;
    public const uint ObjectUpdateComposer = 1260;
    public const uint ObjectDataUpdateComposer = 2660;
    public const uint ObjectsDataUpdateComposer = 1187;
    public const uint FurniRecolorUpdateComposer = 3554;
    public const uint ObjectRemoveComposer = 3573;
    public const uint ObjectRemoveMultipleComposer = 2547;
    public const uint ItemRemoveMultipleComposer = 678;
    public const uint SlideObjectBundleComposer = 895;
    public const uint ItemsComposer = 3541;
    public const uint ItemAddComposer = 2159;
    public const uint ItemUpdateComposer = 2933;
    // Plus-only id, not an official one: furni metadata for the entries above. 5120 is free in the client's and Volt-Renderer's
    // incoming tables.
    public const uint FurnitureMetadataComposer = 5120;
    public const uint WalkPreviewComposer = 5121;
    // Carries every named message between a server plugin and its client part (client_extensions range).
    public const uint PluginMessageComposer = 4090;
    public const uint ItemRemoveComposer = 1477;

    // Room Session
    public const uint RoomForwardComposer = 3194;
    public const uint RoomReadyComposer = 3023;
    public const uint OpenConnectionComposer = 9;
    public const uint CloseConnectionComposer = 2065;
    public const uint FlatAccessibleComposer = 78;
    public const uint CantConnectComposer = 1855;

    // Room Permissions
    public const uint YouAreControllerComposer = 3698;
    public const uint YouAreNotControllerComposer = 3068;
    public const uint YouAreOwnerComposer = 2753;

    // Room Settings
    public const uint RoomSettingsDataComposer = 1438;
    public const uint RoomSettingsSavedComposer = 2383;
    public const uint RoomSettingsSaveErrorComposer = 3986;
    public const uint FlatControllerRemovedComposer = 3375;
    public const uint FlatControllerAddedComposer = 1370;
    public const uint RoomRightsListComposer = 277;

    // Room Furniture
    public const uint WiredValidationErrorComposer = 1505;
    public const uint WiredMonitorDataComposer = 5101;
    public const uint WiredRoomLogPageComposer = 2033;
    public const uint WiredRoomSettingsDataComposer = 5102;
    public const uint WiredRoomSettingsComposer = 3323;
    public const uint WiredRewardResultComposer = 170;
    public const uint WiredMovementsComposer = 3847;
    public const uint WiredClickSettingsComposer = 1052;
    public const uint WiredClickUserResponseComposer = 3389;
    public const uint InClientLinkComposer = 2757;
    public const uint WiredVariableFxConfigsComposer = 2729;
    public const uint WiredVariableFxConfigsRemovedComposer = 626;
    public const uint WiredVariableFxStatusComposer = 1945;
    public const uint WiredVariableFxStatusRemovedComposer = 3877;
    public const uint WiredUserVariablesDataComposer = 5103;
    public const uint WiredAllVariablesHashComposer = 479;
    public const uint WiredAllVariablesDiffComposer = 2917;
    public const uint WiredVariableHoldersPageComposer = 9461;
    public const uint WiredVariableHoldersComposer = 9462;
    public const uint HideWiredConfigComposer = 769;
    public const uint WiredEffectConfigComposer = 2029;
    public const uint WiredSelectorConfigComposer = 1032;
    public const uint WiredAddonConfigComposer = 2181;
    public const uint WiredVariableConfigComposer = 3739;
    public const uint WiredConditionConfigComposer = 850;
    public const uint WiredTriggeRconfigComposer = 3339;
    public const uint MoodlightConfigComposer = 1771;
    public const uint GroupFurniSettingsComposer = 3179;
    public const uint OpenGiftComposer = 2683;

    // Navigator
    public const uint UpdateFavouriteRoomComposer = 3262;
    public const uint NavigatorLiftedRoomsComposer = 3923;
    public const uint NavigatorPreferencesComposer = 101;
    public const uint NavigatorFlatCatsComposer = 380;
    public const uint NavigatorMetaDataParserComposer = 2794;
    public const uint NavigatorCollapsedCategoriesComposer = 3017;

    // Messenger
    public const uint BuddyListComposer = 2882;
    public const uint FriendRequestsComposer = 1169;
    public const uint NewBuddyRequestComposer = 3446;

    // Moderation
    public const uint ModeratorInitComposer = 718;
    public const uint ModeratorUserRoomVisitsComposer = 2356;
    public const uint ModeratorRoomChatlogComposer = 1219;
    public const uint ModeratorUserInfoComposer = 2648;
    public const uint ModeratorSupportTicketResponseComposer = 2140;
    public const uint ModeratorUserChatlogComposer = 2963;
    public const uint ModeratorRoomInfoComposer = 1460;
    public const uint ModeratorSupportTicketComposer = 3779;
    public const uint ModeratorTicketChatlogComposer = 1929;
    public const uint CallForHelpPendingCallsComposer = 2398;
    public const uint CfhTopicsInitComposer = 1398;

    // Inventory
    public const uint CreditBalanceComposer = 3643;
    public const uint BadgesComposer = 3249;
    public const uint BadgeLeaderboardComposer = 3294;
    public const uint FurniListAddComposer = 3095;
    public const uint FurniListNotificationComposer = 3885;
    public const uint FurniListRemoveComposer = 2309;
    public const uint FurniListRemoveMultipleComposer = 2573;
    public const uint FurniListComposer = 3396;
    public const uint FurniListUpdateComposer = 304;
    public const uint AvatarEffectsComposer = 1980;
    public const uint AvatarEffectActivatedComposer = 1697;
    public const uint AvatarEffectExpiredComposer = 3746;
    public const uint AvatarEffectAddedComposer = 3016;
    public const uint TradingErrorComposer = 2174;
    public const uint TradingAcceptComposer = 2020;
    public const uint TradingStartComposer = 1536;
    public const uint TradingUpdateComposer = 3295;
    public const uint TradingClosedComposer = 291;
    public const uint TradingCompleteComposer = 2686;
    public const uint TradingFinishComposer = 2127;

    // Inventory Achievements
    public const uint AchievementsComposer = 286;
    public const uint AchievementScoreComposer = 1475;
    public const uint AchievementUnlockedComposer = 3488;
    public const uint AchievementProgressedComposer = 2382;

    // Notifications
    public const uint ActivityPointsComposer = 3091;
    public const uint HabboActivityPointNotificationComposer = 3531;

    // Users
    public const uint ScrSendUserInfoComposer = 3707;
    public const uint IgnoredUsersComposer = 3124;

    // Groups
    public const uint UnknownGroupComposer = 240;
    public const uint GroupMembershipRequestedComposer = 1406;
    public const uint ManageGroupComposer = 937;
    public const uint HabboGroupBadgesComposer = 498;
    public const uint NewGroupInfoComposer = 3253;
    public const uint GroupInfoComposer = 2814;
    public const uint GroupCreationWindowComposer = 22;
    public const uint SetGroupIdComposer = 621;
    public const uint GroupMembersComposer = 3646;
    public const uint UpdateFavouriteGroupComposer = 1803;
    public const uint GroupMemberUpdatedComposer = 1444;
    public const uint GuildMemberFurniCountInHQComposer = 1047;
    public const uint GroupDeactivatedComposer = 155;
    public const uint RefreshFavouriteGroupComposer = 1304;
    public const uint HabboGroupJoinFailedComposer = 929;
    public const uint GuildEditFailedComposer = 2250;
    public const uint GuildMemberMgmtFailedComposer = 2606;
    public const uint GroupListResultComposer = 3388;
    public const uint GroupInvitationActionResultComposer = 2354;
    public const uint GroupInvitationCountComposer = 1937;
    public const uint GroupInvitationChangedComposer = 1022;
    public const uint GroupInvitationSettingsComposer = 3946;
    public const uint GroupInvitationSentComposer = 2326;

    // Group Forums
    public const uint ForumsListDataComposer = 978;
    public const uint ForumDataComposer = 3772;
    public const uint ThreadCreatedComposer = 3441;
    public const uint ThreadDataComposer = 2220;
    public const uint ThreadsListDataComposer = 3900;
    public const uint ThreadUpdatedComposer = 353;
    public const uint ThreadReplyComposer = 1918;
    public const uint ForumsUnreadCountComposer = 2591;

    // Sound
    public const uint SoundSettingsComposer = 1089;

    public const uint AvatarAspectUpdateComposer = 708;
    public const uint HelperToolComposer = 134;
    public const uint RoomErrorNotifComposer = 3525;
    public const uint FollowFriendFailedComposer = 3400;

    public const uint FindFriendsProcessResultComposer = 1236;
    public const uint UserChangeComposer = 3373;
    public const uint FloorHeightMapComposer = 917;
    public const uint RoomInfoUpdatedComposer = 3480;
    public const uint MessengerErrorComposer = 1100;
    public const uint MarketplaceCanMakeOfferResultComposer = 3894;
    public const uint GameAccountStatusComposer = 3963;
    public const uint GuestRoomSearchResultComposer = 3304;
    public const uint NewUserExperienceGiftOfferComposer = 2878;
    public const uint UpdateUsernameComposer = 2031;
    public const uint VoucherRedeemOkComposer = 3130;
    public const uint FigureSetIdsComposer = 3660;
    public const uint StickyNoteComposer = 2064;
    public const uint UserRemoveComposer = 1977;
    public const uint GetGuestRoomResultComposer = 2130;
    public const uint DoorbellComposer = 2545;

    public const uint GiftWrappingConfigurationComposer = 3306;
    public const uint GetRelationshipsComposer = 2796;
    public const uint FriendNotificationComposer = 1310;
    public const uint BadgeEditorPartsComposer = 3636;
    public const uint TraxSongInfoComposer = 1383;
    public const uint PostUpdatedComposer = 3377;
    public const uint UserUpdateComposer = 1832;
    public const uint MutedComposer = 3048;
    public const uint MarketplaceConfigurationComposer = 2336;
    public const uint CheckGnomeNameComposer = 2929;
    public const uint OpenBotActionComposer = 2042;
    public const uint FavouritesComposer = 527;
    public const uint TalentLevelUpComposer = 2774;

    public const uint UserTagsComposer = 65514;
    public const uint CampaignComposer = 2972;
    public const uint BonusRareInfoComposer = 2480;
    public const uint RoomEventComposer = 2171;
    public const uint MarketplaceItemStatsComposer = 3314;
    public const uint HabboSearchResultComposer = 3059;
    public const uint PetHorseFigureInformationComposer = 184;
    public const uint PetInventoryComposer = 765;
    public const uint PingComposer = 3176;
    public const uint RentableSpaceComposer = 887;
    public const uint GetYouTubePlaylistComposer = 298;
    public const uint RespectNotificationComposer = 1017;
    public const uint RecyclerPrizesComposer = 2918;
    public const uint RecyclerStatusComposer = 624;
    public const uint RecyclerFinishedComposer = 1085;
    public const uint GetRoomBannedUsersComposer = 220;
    public const uint RoomRatingComposer = 2939;
    public const uint PlayableGamesComposer = 65482;
    public const uint TalentTrackLevelComposer = 3422;
    public const uint JoinQueueComposer = 65499;
    public const uint MarketPlaceOwnOffersComposer = 2221;
    public const uint PetBreedingComposer = 1364;
    public const uint GoToBreedingNestFailureComposer = 1550;
    public const uint SubmitBullyReportComposer = 1171;
    public const uint UserNameChangeComposer = 105;
    public const uint FriendFurniStartConfirmationComposer = 1967;
    public const uint GuideReportingStatusComposer = 2572;
    public const uint VoucherRedeemErrorComposer = 331;
    public const uint PurchaseErrorComposer = 2081;
    public const uint CampaignCalendarDoorOpenedComposer = 1448;
    public const uint FriendListUpdateComposer = 253;

    public const uint UserFlatCatsComposer = 1570;
    public const uint UnbanUserFromRoomComposer = 3951;
    public const uint PetTrainingPanelComposer = 542;
    public const uint PetAddedToInventoryComposer = 836;
    public const uint PetRemovedFromInventoryComposer = 619;
    public const uint PetLevelNotificationComposer = 3527;
    public const uint PetStatusUpdateComposer = 886;
    public const uint PetLevelUpdateComposer = 1812;
    public const uint PetBreedingResultComposer = 2175;
    public const uint PetSupplementedNotificationComposer = 730;
    public const uint FlatAccessDeniedComposer = 1287;
    public const uint LatencyPingResponseComposer = 3784;
    public const uint HabboUserBadgesComposer = 2586;
    public const uint HeightMapUpdateComposer = 3789;
    public const uint HeightMapComposer = 1153;

    public const uint CanCreateRoomComposer = 1374;
    public const uint InstantMessageErrorComposer = 3165;
    public const uint GnomeBoxComposer = 976;
    public const uint IgnoreStatusComposer = 1568;
    public const uint PetInformationComposer = 549;
    public const uint NavigatorSearchResultSetComposer = 10;
    public const uint ConcurrentUsersGoalProgressComposer = 1079;
    public const uint VideoOffersRewardsComposer = 2376;
    public const uint SanctionStatusComposer = 1526;
    public const uint GetYouTubeVideoComposer = 741;
    public const uint CheckPetNameComposer = 511;
    public const uint RespectPetNotificationComposer = 2607;
    public const uint EnforceCategoryUpdateComposer = 374;
    public const uint CommunityGoalHallOfFameComposer = 2652;
    public const uint RoomOccupiedTilesComposer = 2634;
    public const uint SendGameInvitationComposer = 65415;
    public const uint GiftWrappingErrorComposer = 634;
    public const uint PromoArticlesComposer = 1916;
    public const uint Game1WeeklyLeaderboardComposer = 65423;
    public const uint RentableSpacesErrorComposer = 1008;
    public const uint AddExperiencePointsComposer = 1481;
    public const uint GetRoomFilterListComposer = 1397;
    public const uint GameAchievementListComposer = 49;
    public const uint PromotableRoomsComposer = 280;
    public const uint RoomEntryTileComposer = 3811;
    public const uint RoomEntryInfoComposer = 909;
    public const uint RoomNotificationComposer = 3;
    public const uint ClubGiftsComposer = 1704;
    public const uint MOTDNotificationComposer = 784;
    public const uint PopularRoomTagsResultComposer = 2897;
    public const uint NewConsoleMessageComposer = 2057;
    public const uint RoomPropertyComposer = 2829;
    public const uint MarketPlaceOffersComposer = 228;
    public const uint TalentTrackComposer = 12;
    public const uint ProfileInformationComposer = 2436;
    public const uint BadgeDefinitionsComposer = 1413;
    public const uint Game2WeeklyLeaderboardComposer = 66;
    public const uint NameChangeUpdateComposer = 1249;
    public const uint RoomVisualizationSettingsComposer = 3547;
    public const uint MarketplaceMakeOfferResultComposer = 2861;
    public const uint FlatCreatedComposer = 2924;
    public const uint BotInventoryComposer = 1835;
    public const uint LoadGameComposer = 65477;
    public const uint UpdateMagicTileComposer = 65486;
    public const uint MaintenanceStatusComposer = 3376;
    public const uint Game3WeeklyLeaderboardComposer = 1764;
    public const uint GameListComposer = 65500;
    public const uint RoomMuteSettingsComposer = 631;
    public const uint RoomInviteComposer = 124;
    public const uint FriendFurniOtherLockConfirmedComposer = 2495;
    public const uint FriendFurniCancelLockComposer = 65420;
    public const uint BroadcastMessageAlertComposer = 3464;
    public const uint ModeratorMessageComposer = 3203;
    public const uint MarketplaceCancelOfferResultComposer = 450;
    public const uint MarketplaceBuyOfferResultComposer = 1179;
    public const uint NavigatorSettingsComposer = 2855;

    public const uint MessengerInitComposer = 211;
    public const uint PollContentsComposer = 358;
    public const uint PollOfferComposer = 2312;
    public const uint RoomUseHabbiconComposer = 1898;
    public const uint AllowedChatStylesComposer = 9340;
    public const uint CreatableRoomModelsComposer = 9341;
    public const uint UserHabbiconsComposer = 2544;
    public const uint UserHabbiconStatusChangedComposer = 11;
    public const uint HabbiconShopDataComposer = 1115;
    public const uint HabbiconInfoComposer = 50;
    public const uint MessengerMessageAckComposer = 4902;
    public const uint MessengerMessageFailedComposer = 4903;
    public const uint MessengerMessageComposer = 4904;
    // Camera internal IDs; wire IDs are revision-specific.
    public const uint InitCameraComposer = 7;
    public const uint CameraStorageUrlComposer = 2511;
    public const uint CameraPurchaseOKComposer = 2381;
    public const uint CameraPublishStatusComposer = 2838;
    public const uint CompetitionStatusComposer = 1775;
    public const uint ThumbnailStatusComposer = 1476;
    public const uint RewardTracksComposer = 2268;
    public const uint RewardTrackClaimResultComposer = 1449;
    public const uint RewardTrackProgressComposer = 3353;
    public const uint RewardTrackPremiumPurchaseResultComposer = 1186;
    // Daily tasks.
    public const uint ActiveDailyTasksComposer = 3154;
    public const uint DailyTasksAddedComposer = 1360;
    public const uint DailyTaskUpdatedComposer = 2743;
    public const uint HabboClubExtendOfferComposer = 3443;
    public const uint ClubGiftReceivedComposer = 2893;
    public const uint PickMonthlyClubGiftComposer = 3606;
    // SnowStorm (AIR Game2).
    public const uint Game2GameDirectoryStatusComposer = 189;
    public const uint Game2GameCreatedComposer = 268;
    public const uint Game2InArenaQueueComposer = 3166;
    public const uint Game2GameLongDataComposer = 2165;
    public const uint Game2StartCounterComposer = 1914;
    public const uint Game2UserJoinedGameComposer = 721;
    public const uint Game2UserLeftGameComposer = 3509;
    public const uint Game2StopCounterComposer = 2290;
    public const uint Game2GameStartedComposer = 1824;
    public const uint Game2EnterArenaComposer = 1558;
    public const uint Game2ArenaEnteredComposer = 1445;
    public const uint Game2EnterArenaFailedComposer = 1225;
    public const uint Game2GameStatusComposer = 661;
    public const uint Game2FullGameStatusComposer = 800;
    public const uint Game2StageStartingComposer = 3855;
    public const uint Game2StageLoadComposer = 2955;
    public const uint Game2RejoinPreviousRoomComposer = 2254;
    public const uint Game2StageStillLoadingComposer = 2245;
    public const uint Game2GameEndingComposer = 1537;
    public const uint Game2GameChatComposer = 2263;
    public const uint Game2StageRunningComposer = 2986;
    public const uint Game2StageEndingComposer = 3092;
    public const uint Game2PlayerExitedGameArenaComposer = 843;
    public const uint Game2PlayerRematchesComposer = 2373;
    public const uint Game2JoiningGameFailedComposer = 3520;
    public const uint Game2StartingGameFailedComposer = 2605;
    public const uint Game2GameCancelledComposer = 2723;
    public const uint Game2GameNotFoundComposer = 1668;
    public const uint Game2UserBlockedComposer = 2160;
    public const uint Game2TotalLeaderboardComposer = 2952;
    public const uint Game2FriendsLeaderboardComposer = 446;
    public const uint Game2WeeklyFriendsLeaderboardComposer = 695;
    public const uint Game2TotalGroupLeaderboardComposer = 1997;
    public const uint Game2WeeklyGroupLeaderboardComposer = 1329;
    public const uint SnowWarGameTokensComposer = 457;
    public const uint CraftableProductsComposer = 2002;
    public const uint CraftingRecipeComposer = 2676;
    public const uint CraftingResultComposer = 2730;
    public const uint CraftingRecipesAvailableComposer = 2135;
    // Room music
    public const uint JukeboxPlaylistComposer = 832;
    public const uint JukeboxPlaylistFullComposer = 960;
    public const uint NowPlayingComposer = 1547;
    public const uint OfficialSongIdComposer = 2711;
    public const uint SoundMachinePlaylistComposer = 3891;
    public const uint SongDisksInventoryComposer = 1894;
    public const uint QuizDataComposer = 3217;
    public const uint QuizResultsComposer = 3766;
    public const uint CampaignCalendarDataComposer = 3682;
    public const uint WiredVariableInspectionDataComposer = 9483;
    public const uint WiredEnvironmentComposer = 3941;
    public const uint WiredUiOpenConfigurationComposer = 2991;
    public const uint WiredUiConfigurationComposer = 56;
    public const uint WiredUiUpdateResultComposer = 3596;
    public const uint WiredUiShowComposer = 1271;
    public const uint WiredUiCloseComposer = 1873;
    public const uint WiredUiInputResultComposer = 3271;
    public const uint AreaHideComposer = 3924;
    public const uint ConfigurationItemStatesComposer = 3650;
    public const uint UserNftChatStylesComposer = 2339;
    public const uint RaidProtectionCapabilityComposer = 3651;
    public const uint WiredUserVariablesData64Composer = 9480;
    public const uint WiredVariableHolders64Composer = 9481;
    public const uint WiredVariableHoldersPage64Composer = 9482;
    // Wired chests and wired transactions; see reviews/chest-protocol-map.md.
    public const uint WiredChestOpenComposer = 1270;
    public const uint WiredChestSettingsUpdatedComposer = 1542;
    public const uint WiredChestUpgradeComposer = 23;
    public const uint WiredChestCoinsComposer = 149;
    public const uint WiredChestFurniChunkComposer = 1868;
    public const uint WiredChestFurniUpdateComposer = 504;
    public const uint WiredTransactionFailComposer = 1382;
    public const uint WiredTransactionSuccessComposer = 652;
    public const uint WiredTradeErrorComposer = 3645;
    public const uint WiredChestTradeOpenComposer = 333;
    public const uint WiredChestTradeItemsComposer = 26;
    public const uint WiredChestTradeCancelledComposer = 2537;
    public const uint WiredChestTradeCompletedComposer = 2014;
    public const uint WiredTransactionLogListComposer = 244;

    // October wired boxes.
    public const uint WiredFurniTransparencyComposer = 794;
    public const uint WiredUserTransparencyComposer = 276;
    public const uint WiredFurniHighlightComposer = 3288;
    public const uint WiredWebApiKeyComposer = 1143;
    public const uint WiredVariableLeaderboardSnapshotComposer = 3981;
    public const uint WiredVariableLeaderboardChunkComposer = 2960;
    public const uint WiredLabelsComposer = 2515;
    public const uint WiredLabelsUpdateComposer = 1858;
    public const uint WiredLinkOpenComposer = 231;
    public const uint WiredLinkConfigurationComposer = 3078;
    public const uint WiredLinkOperationResultComposer = 2553;
    public const uint WiredLinkConnectionsComposer = 89;
    public const uint WiredLinkNetworkInvalidatedComposer = 2349;
    public const uint WiredUserHighlightComposer = 3806;
    public const uint WiredFurniVisualizationStateComposer = 524;
    public const uint WiredUserVisualizationStateComposer = 874;
    public const uint ObjectRemoveConfirmComposer = 2919;
    public const uint YouArePlayingGameComposer = 902;
    public const uint WiredContractOpenComposer = 205;
    public const uint WiredContractContentsComposer = 2777;
    public const uint WiredContractUpdateResultComposer = 3189;
    public const uint WiredClickFurniResponseComposer = 3571;

    // Wired monitor.
    public const uint WiredRoomStatsComposer = 2406;
    public const uint WiredErrorLogsComposer = 3687;
    // Wired menu permissions, sent on room entry.
    public const uint WiredPermissionsComposer = 3337;
    // Answers WiredGetVariablesForObject.
    public const uint WiredVariablesForObjectComposer = 1070;
    // Answers of the Variables tab's Highlight, Delete and Manage buttons.
    public const uint WiredAllVariableHoldersComposer = 2746;
    public const uint WiredUserVariablesListComposer = 2287;
    public const uint WiredUserPermanentVariablesComposer = 2698;
    public const uint WiredSetUserPermanentVariableResultComposer = 1943;
    public const uint WiredMenuErrorComposer = 1320;

    // Free product claims (cursed dragon adoption) and the new-feature promo expiry.
    public const uint HasClaimedProductResponseComposer = 2380;
    public const uint ClaimProductResultComposer = 339;
    public const uint SecondsUntilComposer = 2964;

    public const uint MysteryBoxKeysComposer = 3523;
    public const uint ShowMysteryBoxWaitComposer = 2367;
    public const uint CancelMysteryBoxWaitComposer = 2399;
    public const uint GotMysteryBoxPrizeComposer = 775;
}
