#include "FFGameState.h"
#include "FFMapBuilder.h"
#include "Net/UnrealNetwork.h"
#include "Engine/World.h"

AFFGameState::AFFGameState()
{
}

void AFFGameState::BeginPlay()
{
	Super::BeginPlay();
	// De map wordt op elke machine (server en clients) lokaal opgebouwd uit
	// dezelfde lijsten, dus er hoeft geen geometrie over het netwerk.
	// GOK: MapName is bij BeginPlay op de client nog standaard; zolang er
	// maar een map is maakt dat niet uit.
	// Staat de map al in het level (Content/Maps/Dagbesteding)? Dan niets bouwen.
	const bool bBaked = AFFMapBuilder::HasBakedMap(GetWorld());
	UE_LOG(LogTemp, Display, TEXT("[FrontlineForge] map: %s"), bBaked ? TEXT("uit het level") : TEXT("in code gebouwd"));
	if (bBaked) return;
	FActorSpawnParameters P;
	P.SpawnCollisionHandlingOverride = ESpawnActorCollisionHandlingMethod::AlwaysSpawn;
	Map = GetWorld()->SpawnActor<AFFMapBuilder>(AFFMapBuilder::StaticClass(), FTransform::Identity, P);
}

void AFFGameState::GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const
{
	Super::GetLifetimeReplicatedProps(OutLifetimeProps);
	DOREPLIFETIME(AFFGameState, Team1Name);
	DOREPLIFETIME(AFFGameState, Team2Name);
	DOREPLIFETIME(AFFGameState, Team1Score);
	DOREPLIFETIME(AFFGameState, Team2Score);
	DOREPLIFETIME(AFFGameState, ScoreLimit);
	DOREPLIFETIME(AFFGameState, RoundEndsAt);
	DOREPLIFETIME(AFFGameState, WinnerTeam);
	DOREPLIFETIME(AFFGameState, MapName);
	DOREPLIFETIME(AFFGameState, bTeam1NameLocked);
	DOREPLIFETIME(AFFGameState, bTeam2NameLocked);
}

FString AFFGameState::GetTeamName(uint8 Team) const
{
	if (Team == 1) return Team1Name;
	if (Team == 2) return Team2Name;
	return TEXT("Toeschouwer");
}

float AFFGameState::GetRemainingTime() const
{
	return FMath::Max(0.f, (float)(RoundEndsAt - GetServerWorldTimeSeconds()));
}

void AFFGameState::MulticastKill_Implementation(const FFFKillEvent& Event)
{
	const double Now = FPlatformTime::Seconds();
	KillFeed.Add(TPair<double, FFFKillEvent>(Now, Event));
	while (KillFeed.Num() > 6) KillFeed.RemoveAt(0);
}
