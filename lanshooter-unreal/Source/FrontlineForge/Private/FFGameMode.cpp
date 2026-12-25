#include "FFGameMode.h"
#include "FFGameState.h"
#include "FFPlayerState.h"
#include "FFPlayerController.h"
#include "FFCharacter.h"
#include "FFHUD.h"
#include "FFMapBuilder.h"
#include "FFWeapons.h"
#include "GameFramework/PlayerStart.h"
#include "GameFramework/SpectatorPawn.h"
#include "Components/CapsuleComponent.h"
#include "Kismet/GameplayStatics.h"
#include "Engine/World.h"
#include "TimerManager.h"
#include "EngineUtils.h"

AFFGameMode::AFFGameMode()
{
	GameStateClass = AFFGameState::StaticClass();
	PlayerStateClass = AFFPlayerState::StaticClass();
	PlayerControllerClass = AFFPlayerController::StaticClass();
	DefaultPawnClass = AFFCharacter::StaticClass();
	SpectatorClass = ASpectatorPawn::StaticClass();
	HUDClass = AFFHUD::StaticClass();
	bStartPlayersAsSpectators = true;
	bUseSeamlessTravel = false;
}

static FString EnvOr(const TCHAR* Name, const FString& Fallback)
{
	const FString V = FPlatformMisc::GetEnvironmentVariable(Name);
	return V.IsEmpty() ? Fallback : V;
}

void AFFGameMode::InitGame(const FString& MapName, const FString& Options, FString& ErrorMessage)
{
	Super::InitGame(MapName, Options, ErrorMessage);

	// Instellingen: opdrachtregel/URL-opties > env-variabelen > standaard.
	AdminPassword = UGameplayStatics::ParseOption(Options, TEXT("AdminPassword"));
	if (AdminPassword.IsEmpty()) FParse::Value(FCommandLine::Get(), TEXT("AdminPassword="), AdminPassword);
	if (AdminPassword.IsEmpty()) AdminPassword = EnvOr(TEXT("LANSHOOTER_ADMIN_PASSWORD"), TEXT(""));
	ScoreLimit = FCString::Atoi(*EnvOr(TEXT("LANSHOOTER_SCORE_LIMIT"), FString::FromInt(ScoreLimit)));
	RoundMinutes = FCString::Atof(*EnvOr(TEXT("LANSHOOTER_ROUND_MINUTES"), FString::SanitizeFloat(RoundMinutes)));

	// Beginplek voor toeschouwers, als het level er zelf geen heeft.
	if (AFFMapBuilder::FindStarts(GetWorld(), "Spectator").Num() == 0)
	{
		FActorSpawnParameters P;
		P.SpawnCollisionHandlingOverride = ESpawnActorCollisionHandlingMethod::AlwaysSpawn;
		APlayerStart* Start = GetWorld()->SpawnActor<APlayerStart>(APlayerStart::StaticClass(), AFFMapBuilder::GetSpectatorStart(), P);
		if (Start) Start->PlayerStartTag = "Spectator";
	}
}

AActor* AFFGameMode::ChoosePlayerStart_Implementation(AController* Player)
{
	// Iedereen begint als toeschouwer; teamplekken worden in PickSpawn verdeeld.
	const TArray<APlayerStart*> Starts = AFFMapBuilder::FindStarts(GetWorld(), "Spectator");
	return Starts.Num() > 0 ? Starts[0] : Super::ChoosePlayerStart_Implementation(Player);
}

void AFFGameMode::BeginPlay()
{
	Super::BeginPlay();
	if (AFFGameState* GS = GetGameState<AFFGameState>())
	{
		const FString Options = OptionsString;
		FString T1 = UGameplayStatics::ParseOption(Options, TEXT("Team1"));
		FString T2 = UGameplayStatics::ParseOption(Options, TEXT("Team2"));
		T1.ReplaceInline(TEXT("_"), TEXT(" "));
		T2.ReplaceInline(TEXT("_"), TEXT(" "));
		if (T1.IsEmpty()) T1 = EnvOr(TEXT("LANSHOOTER_TEAM1"), TEXT(""));
		if (T2.IsEmpty()) T2 = EnvOr(TEXT("LANSHOOTER_TEAM2"), TEXT(""));
		if (!T1.IsEmpty() && T1 != TEXT("Team 1")) SetTeamName(1, T1, true);
		if (!T2.IsEmpty() && T2 != TEXT("Team 2")) SetTeamName(2, T2, true);
		GS->ScoreLimit = ScoreLimit;
		GS->MapName = FName(*EnvOr(TEXT("LANSHOOTER_MAP"), TEXT("dagbesteding")));
	}
	StartRound();
	GetWorldTimerManager().SetTimer(RoundTimer, this, &AFFGameMode::CheckRoundTimer, 1.f, true);
	UE_LOG(LogTemp, Display, TEXT("[FrontlineForge] server klaar, poort %d, max %d per team"), GetWorld()->URL.Port, MaxPerTeam);
}

void AFFGameMode::PostLogin(APlayerController* NewPlayer)
{
	Super::PostLogin(NewPlayer);
	if (AFFPlayerState* PS = NewPlayer->GetPlayerState<AFFPlayerState>())
	{
		PS->Team = 0;   // eerst toeschouwer; team kiezen in het teamscherm
	}
}

void AFFGameMode::Logout(AController* Exiting)
{
	if (Exiting && Exiting->GetPawn()) Exiting->GetPawn()->Destroy();
	Super::Logout(Exiting);
}

int32 AFFGameMode::CountTeam(uint8 Team, const AController* Except) const
{
	int32 N = 0;
	if (const AGameStateBase* GS = GameState)
	{
		for (APlayerState* P : GS->PlayerArray)
		{
			const AFFPlayerState* FP = Cast<AFFPlayerState>(P);
			if (FP && FP->Team == Team && FP->GetOwner() != Except) N++;
		}
	}
	return N;
}

void AFFGameMode::RequestTeam(AFFPlayerController* PC, uint8 Team)
{
	AFFPlayerState* PS = PC ? PC->GetPlayerState<AFFPlayerState>() : nullptr;
	if (!PS || Team > 2) return;
	if (Team != 0 && CountTeam(Team, PC) >= MaxPerTeam)
	{
		PC->ClientMessageNL(TEXT("Dat team is vol (max 12)."));
		return;
	}
	if (PS->Team == Team && PC->GetPawn() && PC->GetPawn()->IsA<AFFCharacter>()) return;
	PS->Team = Team;
	if (APawn* Old = PC->GetPawn())
	{
		if (Old->IsA<AFFCharacter>())
		{
			PC->UnPossess();
			Old->Destroy();
		}
	}
	if (Team == 0)
	{
		PC->ChangeState(NAME_Spectating);
		PC->ClientGotoState(NAME_Spectating);
	}
	// Spawnen gebeurt na de wapenkeuze (RequestLoadout).
}

void AFFGameMode::RequestLoadout(AFFPlayerController* PC, FName Weapon)
{
	AFFPlayerState* PS = PC ? PC->GetPlayerState<AFFPlayerState>() : nullptr;
	if (!PS) return;
	PS->WeaponId = FFWeapons::IsValid(Weapon) ? Weapon : FFWeapons::Default();
	if (PS->Team == 0) return;
	// Nog niet in het spel? Dan nu spawnen. Anders geldt het bij de volgende spawn.
	AFFCharacter* C = Cast<AFFCharacter>(PC->GetPawn());
	if (!C) SpawnPlayer(PC);
}

FTransform AFFGameMode::PickSpawn(uint8 Team)
{
	// PlayerStarts uit het level (te verslepen in de editor), anders de vaste lijst.
	TArray<FTransform> Spots;
	for (const APlayerStart* Start : AFFMapBuilder::FindStarts(GetWorld(), Team == 1 ? FName("Team1") : FName("Team2")))
	{
		Spots.Add(FTransform(Start->GetActorRotation(), Start->GetActorLocation()));
	}
	if (Spots.Num() == 0) Spots = AFFMapBuilder::GetSpawns(Team);
	int32& Next = NextSpawn.FindOrAdd(Team);
	// Om de beurt uitdelen, en een plek overslaan als er iemand staat.
	for (int32 Try = 0; Try < Spots.Num(); Try++)
	{
		const FTransform& T = Spots[(Next + Try) % Spots.Num()];
		bool bFree = true;
		for (TActorIterator<AFFCharacter> It(GetWorld()); It; ++It)
		{
			if (!It->bDead && FVector::Dist2D(It->GetActorLocation(), T.GetLocation()) < 80.f) { bFree = false; break; }
		}
		if (bFree)
		{
			Next = (Next + Try + 1) % Spots.Num();
			return T;
		}
	}
	Next = (Next + 1) % Spots.Num();
	return Spots[Next];
}

void AFFGameMode::SpawnPlayer(AController* C)
{
	AFFPlayerState* PS = C ? C->GetPlayerState<AFFPlayerState>() : nullptr;
	if (!PS || PS->Team == 0) return;
	if (APawn* Old = C->GetPawn())
	{
		C->UnPossess();
		Old->Destroy();
	}
	const FTransform T = PickSpawn(PS->Team);
	FActorSpawnParameters P;
	P.SpawnCollisionHandlingOverride = ESpawnActorCollisionHandlingMethod::AdjustIfPossibleButAlwaysSpawn;
	P.Owner = C;
	AFFCharacter* Ch = GetWorld()->SpawnActor<AFFCharacter>(AFFCharacter::StaticClass(), T, P);
	if (!Ch) return;
	Ch->ServerInitWeapon(PS->WeaponId);
	if (APlayerController* PC = Cast<APlayerController>(C))
	{
		PC->ChangeState(NAME_Playing);
		PC->ClientGotoState(NAME_Playing);
	}
	C->Possess(Ch);
	C->SetControlRotation(T.Rotator());
	C->ClientSetRotation(T.Rotator());
}

void AFFGameMode::RespawnLater(AController* C)
{
	TWeakObjectPtr<AController> Weak(C);
	FTimerHandle H;
	GetWorldTimerManager().SetTimer(H, FTimerDelegate::CreateWeakLambda(this, [this, Weak]()
	{
		AFFGameState* GS = GetGameState<AFFGameState>();
		const AFFCharacter* Body = Weak.IsValid() ? Cast<AFFCharacter>(Weak->GetPawn()) : nullptr;
		if (Body && !Body->bDead) return;             // staat al weer in het veld (nieuwe ronde)
		if (Weak.IsValid() && GS && GS->WinnerTeam == 0) SpawnPlayer(Weak.Get());
	}), RespawnDelay, false);
}

void AFFGameMode::OnPlayerKilled(AController* Victim, AController* Killer, FName Weapon, bool bHeadshot)
{
	AFFGameState* GS = GetGameState<AFFGameState>();
	AFFPlayerState* VPS = Victim ? Victim->GetPlayerState<AFFPlayerState>() : nullptr;
	AFFPlayerState* KPS = Killer ? Killer->GetPlayerState<AFFPlayerState>() : nullptr;
	if (VPS) VPS->Deaths++;
	if (KPS && KPS != VPS)
	{
		KPS->Kills++;
		if (bHeadshot) KPS->Headshots++;
		KPS->SetScore(KPS->GetScore() + (bHeadshot ? 150.f : 100.f));   // score: kill 100, headshot +50
		if (GS && GS->WinnerTeam == 0 && KillsScore())
		{
			if (KPS->Team == 1) GS->Team1Score++;
			if (KPS->Team == 2) GS->Team2Score++;
		}
	}
	if (GS)
	{
		FFFKillEvent E;
		E.Killer = KPS ? KPS->GetPlayerName() : TEXT("?");
		E.Victim = VPS ? VPS->GetPlayerName() : TEXT("?");
		E.Weapon = Weapon;
		E.bHeadshot = bHeadshot;
		E.KillerTeam = KPS ? KPS->Team : 0;
		E.VictimTeam = VPS ? VPS->Team : 0;
		GS->MulticastKill(E);
		if (KillsScore() && GS->WinnerTeam == 0 && (GS->Team1Score >= ScoreLimit || GS->Team2Score >= ScoreLimit))
		{
			EndRound(GS->Team1Score >= ScoreLimit ? 1 : 2);
			return;
		}
	}
	if (Victim) RespawnLater(Victim);
}

void AFFGameMode::StartRound()
{
	AFFGameState* GS = GetGameState<AFFGameState>();
	if (!GS) return;
	GS->Team1Score = GS->Team2Score = 0;
	GS->WinnerTeam = 0;
	GS->RoundEndsAt = GS->GetServerWorldTimeSeconds() + RoundMinutes * 60.f;
	for (APlayerState* P : GS->PlayerArray)
	{
		if (AFFPlayerState* FP = Cast<AFFPlayerState>(P))
		{
			FP->ResetStats();
			if (AController* C = Cast<AController>(FP->GetOwner())) SpawnPlayer(C);
		}
	}
}

void AFFGameMode::EndRound(uint8 Winner)
{
	AFFGameState* GS = GetGameState<AFFGameState>();
	if (!GS || GS->WinnerTeam != 0) return;
	GS->WinnerTeam = Winner;   // HUD toont winnaar + scorebord
	FTimerHandle H;
	GetWorldTimerManager().SetTimer(H, this, &AFFGameMode::StartRound, 15.f, false);
}

void AFFGameMode::CheckRoundTimer()
{
	AFFGameState* GS = GetGameState<AFFGameState>();
	if (!GS || GS->WinnerTeam != 0) return;
	if (GS->GetRemainingTime() <= 0.f)
	{
		EndRound(GS->Team1Score == GS->Team2Score ? 3 : (GS->Team1Score > GS->Team2Score ? 1 : 2));
	}
}

bool AFFGameMode::SetTeamName(uint8 Team, const FString& InName, bool bAdmin)
{
	AFFGameState* GS = GetGameState<AFFGameState>();
	if (!GS || (Team != 1 && Team != 2)) return false;
	FString Name = InName.TrimStartAndEnd().Left(20);
	if (Name.IsEmpty()) return false;
	bool& bLocked = Team == 1 ? GS->bTeam1NameLocked : GS->bTeam2NameLocked;
	if (!bAdmin && bLocked) return false;
	(Team == 1 ? GS->Team1Name : GS->Team2Name) = Name;
	bLocked = true;
	return true;
}

FString AFFGameMode::HandleAdmin(AFFPlayerController* PC, const FString& Password, const FString& Command)
{
	// Op een eigen (listen) server is de host altijd admin.
	const bool bHost = PC && PC->IsLocalController();
	if (!bHost && (AdminPassword.IsEmpty() || Password != AdminPassword)) return TEXT("Fout admin-wachtwoord (of geen wachtwoord ingesteld op de server).");

	TArray<FString> Args;
	Command.ParseIntoArrayWS(Args);
	if (Args.Num() == 0) return TEXT("Opdrachten: teamname <1|2> <naam>, kick <naam>, restart, scorelimit <n>, move <naam> <0|1|2>");
	const FString Cmd = Args[0].ToLower();
	AFFGameState* GS = GetGameState<AFFGameState>();
	auto FindPC = [this](const FString& Name) -> AFFPlayerController*
	{
		for (FConstPlayerControllerIterator It = GetWorld()->GetPlayerControllerIterator(); It; ++It)
		{
			AFFPlayerController* P = Cast<AFFPlayerController>(It->Get());
			if (P && P->PlayerState && P->PlayerState->GetPlayerName().Equals(Name, ESearchCase::IgnoreCase)) return P;
		}
		return nullptr;
	};
	if (Cmd == TEXT("teamname") && Args.Num() >= 3)
	{
		const uint8 T = (uint8)FCString::Atoi(*Args[1]);
		const FString Name = FString::Join(TArrayView<const FString>(Args).Slice(2, Args.Num() - 2), TEXT(" "));
		return SetTeamName(T, Name, true) ? TEXT("Teamnaam aangepast.") : TEXT("Ongeldig team.");
	}
	if (Cmd == TEXT("kick") && Args.Num() >= 2)
	{
		if (AFFPlayerController* T = FindPC(Args[1]))
		{
			if (T->IsLocalController()) return TEXT("Je kunt de host niet kicken.");
			T->ClientReturnToMainMenuWithTextReason(FText::FromString(TEXT("Gekickt door de admin.")));
			return TEXT("Speler gekickt.");
		}
		return TEXT("Speler niet gevonden.");
	}
	if (Cmd == TEXT("move") && Args.Num() >= 3)
	{
		if (AFFPlayerController* T = FindPC(Args[1]))
		{
			const uint8 Team = (uint8)FCString::Atoi(*Args[2]);
			RequestTeam(T, Team);
			if (Team != 0) SpawnPlayer(T);
			return TEXT("Speler verplaatst.");
		}
		return TEXT("Speler niet gevonden.");
	}
	if (Cmd == TEXT("restart")) { StartRound(); return TEXT("Ronde opnieuw gestart."); }
	if (Cmd == TEXT("scorelimit") && Args.Num() >= 2)
	{
		ScoreLimit = FMath::Max(1, FCString::Atoi(*Args[1]));
		if (GS) GS->ScoreLimit = ScoreLimit;
		return TEXT("Scorelimiet aangepast.");
	}
	return TEXT("Onbekende opdracht.");
}
