namespace Plus.Communication.Packets.Incoming;

public static class ClientPacketHeader
{
    // Handshake
    public const uint InitDiffieHandshakeEvent = 827;
    public const uint CompleteDiffieHandshakeEvent = 2325;
    public const uint UniqueIdEvent = 2144;
    public const uint SSOTicketEvent = 2421;
    public const uint InfoRetrieveEvent = 3134;

    // Avatar
    public const uint CheckUserNameEvent = 3262;
    public const uint ChangeUserNameEvent = 22;
    public const uint GetWardrobeEvent = 2774;
    public const uint SaveWardrobeOutfitEvent = 1014;
    public const uint GetUserNftWardrobeEvent = 1126;
    public const uint GetSelectedNftWardrobeOutfitEvent = 922;
    public const uint SaveUserNftWardrobeEvent = 313;

    // Collectibles hub
    public const uint GetCollectibleWalletAddressesEvent = 3908;
    public const uint GetCollectorScoreEvent = 3874;
    public const uint GetNftCollectionsEvent = 731;
    public const uint ClaimNftCollectionBonusEvent = 282;
    public const uint ClaimNftCollectionRewardEvent = 408;
    public const uint GetNftStoreOffersEvent = 2396;
    public const uint PurchaseNftStoreOfferEvent = 3227;
    public const uint GetCollectibleMintableItemTypesEvent = 1385;
    public const uint GetCollectibleMintingEnabledEvent = 1105;
    public const uint MintCollectibleEvent = 2267;
    public const uint GetNftClaimsEvent = 1395;
    public const uint ClaimNftRewardsEvent = 1616;

    //Preferences
    public const uint SetChatStylePreferenceEvent = 3551;
    public const uint SetChatDisplayPreferencesEvent = 1626;
    public const uint SetOnlineIndicatorPreferenceEvent = 3014;
    public const uint SetKeyboardLayoutPreferenceEvent = 1564;
    public const uint SetChatPreferenceEvent = 65476;

    // Wired UI furni
    public const uint WiredUiGetConfigurationEvent = 3257;
    public const uint WiredUiUpdateConfigurationEvent = 2196;
    public const uint WiredUiInputEvent = 1372;
    public const uint WiredUiCloseEvent = 727;

    // Cinematic Wired
    public const uint CompleteCinematicSpeechEvent = 1992;
    public const uint SkipCinematicCameraEvent = 628;

    // Catalog
    public const uint GetCatalogPageEvent = 1557;
    public const uint GetProductOfferEvent = 3515;
    public const uint GetKickbackInfoEvent = 1577;
    public const uint GetClubGiftInfoEvent = 3003;
    public const uint PurchaseFromCatalogEvent = 2929;
    public const uint PurchaseFromCatalogAsGiftEvent = 2607;
    public const uint GetBundleDiscountRulesetEvent = 171;

    // Polls
    public const uint PollStartEvent = 2649;
    public const uint PollRejectEvent = 966;
    public const uint PollAnswerEvent = 1229;

    // Navigator
    public const uint NavigatorAddSavedSearchEvent = 399;
    public const uint NavigatorDeleteSavedSearchEvent = 1145;
    public const uint SetNewNavigatorWindowPreferencesEvent = 2581;
    public const uint NavigatorSetSearchCodeViewModeEvent = 2238;
    public const uint NavigatorAddCollapsedCategoryEvent = 1694;
    public const uint NavigatorRemoveCollapsedCategoryEvent = 462;
    public const uint GetCategoriesWithUserCountEvent = 2675;

    // Messenger
    public const uint GetFriendRequestsEvent = 379;

    // Quests
    public const uint GetQuestListEvent = 3505;
    public const uint StartQuestEvent = 702;
    public const uint GetCurrentQuestEvent = 3512;
    public const uint CancelQuestEvent = 3830;

    // Room Avatar
    public const uint ActionEvent = 29;
    public const uint ApplySignEvent = 870;
    public const uint DanceEvent = 766;
    public const uint SitEvent = 508;
    public const uint ChangeMottoEvent = 2763;
    public const uint LookToEvent = 2031;
    public const uint DropHandItemEvent = 1471;

    // Room Connection
    public const uint OpenFlatConnectionEvent = 1900;
    public const uint GoToFlatEvent = 65442;

    // Room Chat
    public const uint ChatEvent = 2405;
    public const uint ShoutEvent = 3758;
    public const uint WhisperEvent = 3109;

    // Room Engine

    // Room Settings

    // Room Action

    // Users
    public const uint GetIgnoredUsersEvent = 3866;

    // Moderation
    public const uint OpenHelpToolEvent = 1005;
    public const uint CallForHelpPendingCallsDeletedEvent = 1665;
    public const uint ModeratorActionEvent = 1033;
    public const uint ModerationMsgEvent = 566;
    public const uint ModerationMuteEvent = 1095;
    public const uint ModerationTradeLockEvent = 3813;
    public const uint GetModeratorUserRoomVisitsEvent = 1722;
    public const uint ModerationKickEvent = 728;
    public const uint GetModeratorRoomInfoEvent = 327;
    public const uint GetModeratorUserInfoEvent = 3793;
    public const uint GetModeratorRoomChatlogEvent = 1322;
    public const uint ModerateRoomEvent = 1011;
    public const uint GetModeratorUserChatlogEvent = 916;
    public const uint GetModeratorTicketChatlogsEvent = 2186;
    public const uint ModerationCautionEvent = 912;
    public const uint ModerationBanEvent = 1702;
    public const uint SubmitNewTicketEvent = 3656;
    public const uint CloseIssueDefaultActionEvent = 2076;

    // Inventory
    public const uint GetCreditsInfoEvent = 400;
    public const uint GetAchievementsEvent = 3674;
    public const uint GetBadgesEvent = 1341;
    public const uint GetBadgeLeaderboardEvent = 2073;
    public const uint RequestFurniInventoryEvent = 1135;
    public const uint SetActivatedBadgesEvent = 994;
    public const uint AvatarEffectActivatedEvent = 85;
    public const uint AvatarEffectSelectedEvent = 1645;

    public const uint InitTradeEvent = 3959;
    public const uint TradingCancelConfirmEvent = 3709;
    public const uint TradingModifyEvent = 194;
    public const uint TradingOfferItemEvent = 1465;
    public const uint TradingCancelEvent = 2984;
    public const uint TradingConfirmEvent = 1;
    public const uint TradingOfferItemsEvent = 3181;
    public const uint TradingRemoveItemEvent = 993;
    public const uint TradingAcceptEvent = 3383;

    // Register
    public const uint UpdateFigureDataEvent = 750;

    // Groups
    public const uint GetBadgeEditorPartsEvent = 711;
    public const uint GetGroupCreationWindowEvent = 3289;
    public const uint GetGroupFurniSettingsEvent = 1787;
    public const uint DeclineGroupMembershipEvent = 3153;
    public const uint JoinGroupEvent = 318;
    public const uint UpdateGroupColoursEvent = 1671;
    public const uint SetGroupFavouriteEvent = 580;
    public const uint GetGroupMembersEvent = 2258;
    public const uint GetGroupListEvent = 2562;
    public const uint RespondToGroupInvitationEvent = 187;
    public const uint RejectAllGroupInvitationsEvent = 757;
    public const uint CancelGroupInvitationEvent = 2411;
    public const uint GetGroupInvitationSettingsEvent = 2755;
    public const uint SetGroupInvitationSettingsEvent = 2041;
    public const uint InviteUserToGroupEvent = 2711;
    public const uint InviteRoomUserToGroupEvent = 1451;

    // Group Forums
    public const uint PostGroupContentEvent = 2322;
    public const uint GetForumStatsEvent = 2237;
    public const uint GetForumThreadEvent = 2659;
    public const uint UpdateForumReadMarkersEvent = 1503;
    public const uint GetForumsUnreadCountEvent = 2812;
    public const uint CallForHelpFromForumThreadEvent = 3563;
    public const uint CallForHelpFromForumMessageEvent = 320;

    // Sound


    // Ambassador

    public const uint AmbassadorAlertEvent = 1678;

    public const uint RemoveMyRightsEvent = 878;
    public const uint GiveHandItemEvent = 3458;
    public const uint PassCarryItemToPetEvent = 3825;
    public const uint GoToHotelViewEvent = 1454;
    public const uint GetRoomFilterListEvent = 2828;
    public const uint GetPromoArticlesEvent = 2420;
    public const uint ModifyWhoCanRideHorseEvent = 1830;
    public const uint TogglePetBreedingPermissionEvent = 944;
    public const uint BreedPetsEvent = 2826;
    public const uint RemoveFriendEvent = 164;
    public const uint RefreshCampaignEvent = 3634;
    public const uint AcceptFriendEvent = 875;
    public const uint FollowFriendEvent = 2215;
    public const uint SaveBotActionEvent = 1601;
    public const uint LetUserInEvent = 3546;
    public const uint GetMarketplaceItemStatsEvent = 2873;
    public const uint GetSellablePetPalettesEvent = 1137;
    public const uint OpenCampaignCalendarDoorAsStaffEvent = 3027;
    public const uint SetUIFlagsEvent = 1365;
    public const uint DeleteRoomEvent = 1333;
    public const uint SetSoundSettingsEvent = 3456;
    public const uint GetSoundSettingsEvent = 3601;
    public const uint RedeemOfferCreditsEvent = 2467;
    public const uint IncomeRewardStatusEvent = 3726;
    public const uint IncomeRewardClaimEvent = 1472;
    public const uint FriendListUpdateEvent = 348;
    public const uint FriendFurniConfirmLockEvent = 3328;
    public const uint UseHabboWheelEvent = 3029;
    public const uint SaveRoomSettingsEvent = 2318;
    public const uint ToggleMoodlightEvent = 3844;
    public const uint GetDailyQuestEvent = 2132;
    public const uint SetMannequinNameEvent = 1486;
    public const uint OneWayGateEvent = 1651;
    public const uint EventTrackerEvent = 65429;
    public const uint GetOccupiedTilesEvent = 1984;
    public const uint PickUpPetEvent = 1893;
    public const uint GetPetInventoryEvent = 2805;
    public const uint GetRoomEntryTileEvent = 1167;
    public const uint GetOwnOffersEvent = 1307;
    public const uint CheckPetNameEvent = 1723;
    public const uint SetUserFocusPreferenceEvent = 166;
    public const uint SubmitBullyReportEvent = 3783;
    public const uint RemoveRightsEvent = 3885;
    public const uint MakeOfferEvent = 2811;
    public const uint KickUserEvent = 716;
    public const uint GetRoomSettingsEvent = 3603;
    public const uint GetThreadsListDataEvent = 2103;
    public const uint OpenWiredEvent = 2133;
    public const uint WiredMonitorRequestEvent = 10021;
    public const uint WiredRoomLogsPageEvent = 2918;
    public const uint WiredRoomSettingsRequestEvent = 10022;
    public const uint WiredRoomSettingsSaveEvent = 10023;
    public const uint WiredGetRoomSettingsEvent = 3428;
    public const uint WiredSetRoomSettingsEvent = 3743;
    public const uint WiredSetPreferencesEvent = 442;
    public const uint WiredMenuPermissionsSaveEvent = 65465;
    public const uint WiredRoomUpdateEvent = 1470;
    public const uint ClickFurniEvent = 2324;
    public const uint ClickCharacterEvent = 3507;
    public const uint WiredClickUserEvent = 1921;
    public const uint WiredUserVariablesRequestEvent = 10024;
    public const uint WiredUserVariableUpdateEvent = 10025;
    public const uint WiredUserVariableManageEvent = 10026;
    public const uint WiredVariableHoldersPageEvent = 65307;
    public const uint WiredVariableHoldersRequestEvent = 65441;
    public const uint WiredVariableHashesEvent = 358;
    public const uint WiredAllVariablesRequestEvent = 324;
    public const uint SaveWiredEffectConfigEvent = 3307;
    public const uint ApplySnapshotEvent = 2164;
    public const uint SaveWiredSelectorConfigEvent = 2113;
    public const uint SaveWiredAddonConfigEvent = 2975;
    public const uint SaveWiredVariableConfigEvent = 2230;
    public const uint GetRoomEntryDataEvent = 65460;
    public const uint JoinQueueEvent = 65471;
    public const uint CanCreateRoomEvent = 2977;
    public const uint SetTonerEvent = 1018;
    public const uint RecolorFurnitureEvent = 3284;
    public const uint SaveWiredTriggerConfigEvent = 3187;
    public const uint PlaceBotEvent = 2765;
    public const uint MoveEntityInFlatEvent = 3706;
    public const uint GetRelationshipsEvent = 1727;
    public const uint SetMessengerInviteStatusEvent = 805;
    public const uint UseFurnitureEvent = 1968;
    public const uint GetUserFlatCatsEvent = 2414;
    public const uint AssignRightsEvent = 498;
    public const uint GetRoomBannedUsersEvent = 3327;
    public const uint ReleaseTicketEvent = 3089;
    public const uint OpenPlayerProfileEvent = 3917;
    public const uint GetSanctionStatusEvent = 3464;
    public const uint CreditFurniRedeemEvent = 656;
    public const uint DisconnectEvent = 1010;
    public const uint PickupObjectEvent = 586;
    public const uint FindRandomFriendingRoomEvent = 3059;
    public const uint UseSellableClothingEvent = 812;
    public const uint MoveObjectEvent = 3339;
    public const uint GetFurnitureAliasesEvent = 3241;
    public const uint TakeAdminRightsEvent = 2972;
    public const uint ModifyRoomFilterListEvent = 3835;
    public const uint MoodlightUpdateEvent = 2358;
    public const uint GetPetTrainingPanelEvent = 3416;
    public const uint GetSongInfoEvent = 2449;
    public const uint UseWallItemEvent = 2789;
    public const uint GetTalentTrackEvent = 518;
    public const uint GiveAdminRightsEvent = 1508;
    public const uint GetCatalogIndexEvent = 3922;
    public const uint BuildersClubPlaceRoomItemEvent = 3469;
    public const uint BuildersClubPlaceWallItemEvent = 1561;
    public const uint GetGuideReportingStatusEvent = 3228;
    public const uint CancelOfferEvent = 469;
    public const uint SaveWiredConditionConfigEvent = 68;
    public const uint RedeemVoucherEvent = 1227;
    public const uint ThrowDiceEvent = 181;
    public const uint CraftSecretEvent = 158;
    public const uint SetRelationshipEvent = 1136;
    public const uint RequestFriendEvent = 598;
    public const uint MemoryPerformanceEvent = 2453;
    public const uint ToggleYouTubeVideoEvent = 892;
    public const uint SetMannequinFigureEvent = 3539;
    public const uint SetClothingChangeDataEvent = 455;
    public const uint GetEventCategoriesEvent = 818;
    public const uint DeleteGroupThreadEvent = 263;
    public const uint PurchaseGroupEvent = 3911;
    public const uint MessengerInitEvent = 1399;
    public const uint CancelTypingEvent = 1071;
    public const uint GetMoodlightConfigEvent = 2578;
    public const uint GetGroupInfoEvent = 2836;
    public const uint CreateFlatEvent = 780;
    public const uint LatencyPingRequestEvent = 521;
    public const uint GetSelectedBadgesEvent = 1360;
    public const uint AddStickyNoteEvent = 2387;
    public const uint RideHorseEvent = 2336;
    public const uint InitializeNewNavigatorEvent = 3326;
    public const uint GetForumsListDataEvent = 1171;
    public const uint ToggleMuteToolEvent = 2540;
    public const uint UpdateGroupIdentityEvent = 532;
    public const uint UpdateStickyNoteEvent = 799;
    public const uint UnbanUserFromRoomEvent = 608;
    public const uint UnignoreUserEvent = 3878;
    public const uint OpenGiftEvent = 3466;
    public const uint ApplyDecorationEvent = 1020;
    public const uint ScrGetUserInfoEvent = 40;
    public const uint RemoveGroupMemberEvent = 3158;
    public const uint ConfirmRemoveGroupMemberEvent = 957;
    public const uint DiceOffEvent = 3438;
    public const uint YouTubeGetNextVideo = 1631;
    public const uint RemoveFavouriteRoomEvent = 980;
    public const uint RespectUserEvent = 3953;
    public const uint AddFavouriteRoomEvent = 1689;
    public const uint DeclineFriendEvent = 1938;
    public const uint StartTypingEvent = 3236;
    public const uint GetGroupFurniConfigEvent = 1942;
    public const uint SendRoomInviteEvent = 2887;
    public const uint RemoveAllRightsEvent = 1088;
    public const uint GetYouTubeTelevisionEvent = 3938;
    public const uint FindNewFriendsEvent = 216;
    public const uint GetPromotableRoomsEvent = 1397;
    public const uint GetBotInventoryEvent = 3111;
    public const uint GetRentableSpaceEvent = 1125;
    public const uint OpenBotActionEvent = 1929;
    public const uint OpenCampaignCalendarDoorEvent = 3048;
    public const uint DeleteGroupPostEvent = 435;
    public const uint UpdateGroupBadgeEvent = 3449;
    public const uint PlaceObjectEvent = 63;
    public const uint RemoveGroupFavouriteEvent = 3306;
    public const uint UpdateNavigatorSettingsEvent = 310;
    public const uint CheckGnomeNameEvent = 1587;
    public const uint NavigatorSearchEvent = 3982;
    public const uint ToggleStaffPickEvent = 3323;
    public const uint GetPetInformationEvent = 559;
    public const uint GetGuestRoomEvent = 3474;
    public const uint UpdateThreadEvent = 3799;
    public const uint AcceptGroupMembershipEvent = 810;
    public const uint GetMarketplaceConfigurationEvent = 1836;
    public const uint Game2GetWeeklyLeaderboardEvent = 1937;
    public const uint BuyOfferEvent = 1507;
    public const uint RemoveSaddleFromHorseEvent = 1960;
    public const uint GiveRoomScoreEvent = 1820;
    public const uint GetHabboClubWindowEvent = 2613;
    public const uint DeleteStickyNoteEvent = 841;
    public const uint MuteUserEvent = 3044;
    public const uint ApplyHorseEffectEvent = 936;
    public const uint ClientHelloEvent = 4000; //4000
    public const uint HabboSearchEvent = 3024;
    public const uint PickTicketEvent = 2806;
    public const uint GetGiftWrappingConfigurationEvent = 934;
    public const uint GetCraftingRecipesAvailableEvent = 2522;
    public const uint GetThreadDataEvent = 3624;
    public const uint ManageGroupEvent = 3552;
    public const uint PlacePetEvent = 2664;
    public const uint MovePetEvent = 2720;
    public const uint EditRoomPromotionEvent = 2398;
    public const uint UpdateFloorPropertiesEvent = 981;
    public const uint MoveWallItemEvent = 3120;
    public const uint VersionCheckEvent = 270;
    public const uint PongEvent = 3351;
    public const uint DeleteGroupEvent = 3006;
    public const uint UpdateGroupSettingsEvent = 1407;
    public const uint GetRecyclerPrizesEvent = 707;
    public const uint PurchaseRoomAdEvent = 1875;
    public const uint PickUpBotEvent = 2570;
    public const uint GetOffersEvent = 1142;
    public const uint GetHabboGroupBadgesEvent = 239;
    public const uint GetUserTagsEvent = 65382;
    public const uint GetGameAchievementsEvent = 65475;
    public const uint GetBonusRareInfoEvent = 3781;
    public const uint MoveAvatarEvent = 1460;
    public const uint WalkPreviewEvent = 6298;
    // Carries every named message from a client part to its server plugin (client_extensions range).
    public const uint PluginMessageEvent = 4090;
    public const uint SaveBrandingItemEvent = 3875;
    public const uint SetAreaHideEvent = 2837;
    public const uint SaveEnforcedCategorySettingsEvent = 3823;
    public const uint RespectPetEvent = 3739;
    public const uint GetMarketplaceCanMakeOfferEvent = 2442;
    public const uint UpdateMagicTileAdjacentEvent = 321;
    public const uint UpdateMagicTileEvent = 1533;
    public const uint GetStickyNoteEvent = 3622;
    public const uint IgnoreUserEvent = 1042;
    public const uint BanUserEvent = 1450;
    public const uint UpdateForumSettingsEvent = 3205;
    public const uint GetRoomRightsEvent = 1701;
    public const uint SendMsgEvent = 2883;
    public const uint GetMessengerHistoryEvent = 1163;
    public const uint CloseTicketEvent = 1838;

    //NotImplemented

    //Camera
    //public const uint InitCameraEvent =;
    //public const uint PhotoCompetitionEvent =;
    //public const uint PublishPhotoEvent =;
    //public const uint PurchasePhotoEvent =;
    //public const uint RenderRoomEvent =;
    //public const uint RenderRoomThumbnailEvent =;

    //campaign
    //public const uint OpenCampaignCalendarDoorAsStaffEvent =;
    //public const uint OpenCampaignCalendarDoorEvent =;

    //catalog
    public const uint GetHabboClubExtendOfferEvent = 3663;
    public const uint PurchaseBasicMembershipExtensionEvent = 2645;
    public const uint PurchaseVipMembershipExtensionEvent = 1442;
    public const uint SelectClubGiftEvent = 1146;


    //recycler
    public const uint GetRecyclerStatusEvent = 2576;
    public const uint RecyclerRecycleEvent = 2102;


    //FriendList
    //public const uint FriendFurniConfirmLockEvent =;
    //public const uint VisitUserEvent =;

    //crafting
    public const uint CraftEvent = 3269;
    //public const uint CraftSecretEvent =;
    public const uint GetCraftableProductsEvent = 346;
    public const uint GetCraftingRecipeEvent = 1235;
    //public const uint GetCraftingRecipesAvailableEvent =;

    // SnowStorm (AIR Game2).
    public const uint Game2CheckGameDirectoryStatusEvent = 2715;
    public const uint Game2GetAccountGameStatusEvent = 770;
    public const uint Game2QuickJoinEvent = 1573;
    public const uint Game2LeaveLobbyEvent = 2432;
    public const uint Game2LoadStageReadyEvent = 3294;
    public const uint Game2ExitGameEvent = 2300;
    public const uint Game2GameChatEvent = 3797;
    public const uint Game2PlayAgainEvent = 2996;
    public const uint Game2SetUserMoveTargetEvent = 58;
    public const uint Game2ThrowSnowballAtPositionEvent = 1591;
    public const uint Game2ThrowSnowballAtHumanEvent = 1097;
    public const uint Game2MakeSnowballEvent = 2702;
    public const uint Game2RequestFullStatusUpdateEvent = 512;
    public const uint Game2GetTotalLeaderboardEvent = 363;
    public const uint Game2GetFriendsLeaderboardEvent = 3278;
    public const uint Game2GetWeeklyFriendsLeaderboardEvent = 423;
    public const uint Game2GetTotalGroupLeaderboardEvent = 2878;
    public const uint Game2GetWeeklyGroupLeaderboardEvent = 2127;
    public const uint GetSnowWarGameTokensOfferEvent = 2344;
    public const uint PurchaseSnowWarGameTokensOfferEvent = 1925;




    public const uint TriggerHabbiconEvent = 2296;
    public const uint GetHabbiconShopDataEvent = 1249;
    public const uint GetHabbiconInfoEvent = 1052;
    public const uint BuyHabbiconEvent = 2696;
    public const uint BuyHabbiconCollectionEvent = 2694;
    public const uint ClaimHabbiconEvent = 3961;
    public const uint FavoriteHabbiconEvent = 882;
    public const uint UnfavoriteHabbiconEvent = 1143;
    public const uint UnseenResetCategoryEvent = 2733;
    public const uint UnseenResetItemsEvent = 1721;
    public const uint SendHabbiconEvent = 3668;
    // Camera internal IDs; wire IDs are revision-specific.
    public const uint InitCameraEvent = 526;
    public const uint PhotoCompetitionEvent = 2175;
    public const uint PublishPhotoEvent = 914;
    public const uint PurchasePhotoEvent = 107;
    public const uint RenderRoomEvent = 3077;
    public const uint RenderRoomThumbnailEvent = 2724;
    public const uint GetRewardTracksEvent = 9450;
    public const uint ClaimRewardTrackPrizeEvent = 1069;
    public const uint PurchaseRewardTrackPremiumEvent = 541;
    // Daily tasks.
    public const uint GetDailyTasksEvent = 4100;
    public const uint ClaimDailyTaskEvent = 4101;
    public const uint GetQuizQuestionsEvent = 2488;
    public const uint PostQuizAnswersEvent = 1851;
    // Room music
    public const uint AddJukeboxDiskEvent = 2293;
    public const uint RemoveJukeboxDiskEvent = 3108;
    public const uint GetJukeboxPlaylistEvent = 3341;
    public const uint GetSoundMachinePlaylistEvent = 2487;
    public const uint GetUserSongDisksEvent = 1981;
    public const uint GetNowPlayingEvent = 2589;
    public const uint GetOfficialSongIdEvent = 2767;
    public const uint WiredVariableInspectionRequestEvent = 10112;
    public const uint WiredUserVariableUpdate64Event = 10110;
    public const uint WiredUserVariableManage64Event = 10111;
    public const uint WiredUserVariablesRequest64Event = 10113;
    public const uint WiredVariableHoldersRequest64Event = 10114;
    public const uint WiredVariableHoldersPage64Event = 10115;
    // Wired chests and wired trades; see reviews/chest-protocol-map.md.
    public const uint ChestOpenEvent = 1749;
    public const uint ChestCloseEvent = 2809;
    public const uint ChestStartDepositEvent = 474;
    public const uint ChestWithdrawAllEvent = 298;
    public const uint ChestWithdrawFurniEvent = 3413;
    public const uint ChestWithdrawCoinsEvent = 2729;
    public const uint ChestSaveOptionsEvent = 1078;
    public const uint ChestSavePreferencesEvent = 2548;
    public const uint ChestSaveNotificationsEvent = 2535;
    public const uint WiredChestOfferItemsEvent = 874;
    public const uint WiredChestAcceptEvent = 2342;
    public const uint WiredChestCancelEvent = 3168;
    public const uint ChestUpgradeEvent = 660;
    public const uint WiredChestLockEvent = 1593;
    public const uint WiredTransactionGetRoomLogsEvent = 3061;
    public const uint WiredTransactionGetChestLogsEvent = 5;

    // October wired boxes.
    public const uint WiredWebApiKeyRequestEvent = 3288;
    public const uint WiredVariableShareSynchronizeEvent = 421;
    public const uint WiredVariableLeaderboardSubscribeEvent = 979;
    public const uint SaveWiredLabelTextEvent = 1457;
    public const uint SaveWiredLabelSettingsEvent = 1839;
    public const uint WiredLinkRequestConfigEvent = 2633;
    public const uint WiredLinkSaveSelectionEvent = 1745;
    public const uint WiredLinkCreateNetworkEvent = 2394;
    public const uint WiredLinkRenameNetworkEvent = 208;
    public const uint WiredLinkDeleteNetworkEvent = 524;
    public const uint WiredLinkGetConnectionsEvent = 1688;
    public const uint GetWiredContractContentsEvent = 2361;
    public const uint UpdateWiredContractEvent = 1639;
    public const uint WiredContextMenuClickEvent = 1390;
    // Wired tools sandbox donation.
    public const uint SelfDonateItemEvent = 3403;
    // Wired monitor. The monitor tab sends both requests together.
    public const uint GetWiredRoomStatsEvent = 283;
    public const uint GetWiredErrorLogsEvent = 47;
    public const uint ClearWiredErrorLogsEvent = 2048;
    // The inspection tab's value edit, create and delete.
    public const uint WiredSetObjectVariableValueEvent = 3978;
    // The inspection tab's read of one object's variables.
    public const uint WiredGetVariablesForObjectEvent = 2287;
    // The Variables tab's Highlight, Delete and Manage buttons.
    public const uint WiredGetAllVariableHoldersEvent = 1009;
    public const uint WiredDeleteAllVariableHoldersEvent = 3821;
    public const uint WiredGetVariableOwnersPageEvent = 3524;
    public const uint WiredGetUserPermanentVariablesEvent = 3401;
    public const uint WiredSetUserPermanentVariableEvent = 1240;

    // Free product claims (cursed dragon adoption) and the new-feature promo expiry.
    public const uint HasClaimedProductEvent = 1391;
    public const uint ClaimProductEvent = 2271;
    public const uint GetSecondsUntilEvent = 1166;

    public const uint MysteryBoxWaitingCanceledEvent = 1181;
}
