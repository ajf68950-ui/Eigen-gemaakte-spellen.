#include "FFHUD.h"
#include "FFCharacter.h"
#include "FFGameState.h"
#include "FFGoalState.h"
#include "FFOverdriveState.h"
#include "FFPlayerState.h"
#include "FFPlayerController.h"
#include "FFWeapons.h"
#include "Engine/Canvas.h"
#include "Engine/Engine.h"
#include "Engine/Font.h"
#include "Engine/World.h"

static const FLinearColor Orange(0.95f, 0.62f, 0.18f);
static const FLinearColor Team1Col(0.35f, 0.55f, 1.f);
static const FLinearColor Team2Col(1.f, 0.38f, 0.3f);

static FLinearColor TeamColor(uint8 T) { return T == 1 ? Team1Col : (T == 2 ? Team2Col : FLinearColor(0.7f, 0.7f, 0.7f)); }

void AFFHUD::Txt(const FString& Text, float X, float Y, const FLinearColor& Color, float Scale, bool bCenter)
{
	UFont* F = GEngine->GetMediumFont();
	float W = 0.f, H = 0.f;
	if (bCenter) { GetTextSize(Text, W, H, F, Scale * S); X -= W * 0.5f; }
	AHUD::DrawText(Text, FLinearColor(0, 0, 0, 0.8f), X + 1.5f, Y + 1.5f, F, Scale * S);
	AHUD::DrawText(Text, Color, X, Y, F, Scale * S);
}

void AFFHUD::DrawHUD()
{
	Super::DrawHUD();
	if (!Canvas) return;
	S = Canvas->ClipY / 1080.f;
	AFFPlayerController* PC = Cast<AFFPlayerController>(PlayerOwner);
	AFFGameState* GS = GetWorld()->GetGameState<AFFGameState>();
	if (!PC || !GS) return;
	if (PC->GetScreen() == EFFScreen::MainMenu) return;
	if (AFFOverdriveState* Arena = Cast<AFFOverdriveState>(GS)) { DrawOverdrive(PC, Arena); return; }

	AFFCharacter* C = Cast<AFFCharacter>(PC->GetPawn());
	if (C && !C->bDead)
	{
		DrawCrosshair(C);
		DrawStatus(C);
	}
	else if (C && C->bDead)
	{
		const AFFGoalState* Goals = Cast<AFFGoalState>(GS);
		const bool bWait = Goals && Goals->Mode == FFGoals::LastTeam && Goals->GetPhase() != EFFGoalPhase::Warmup;
		Txt(bWait ? TEXT("Je bent uitgeschakeld - volgende ronde doe je weer mee") : TEXT("Je bent uitgeschakeld - zo terug op het veld"), Canvas->ClipX * 0.5f, Canvas->ClipY * 0.62f, FLinearColor(1, 0.4f, 0.35f), 1.4f, true);
	}
	else
	{
		// Toeschouwer
		FString Who = TEXT("Vrije camera");
		if (AFFCharacter* T = Cast<AFFCharacter>(PC->GetSpectateTarget()))
		{
			if (APlayerState* TP = T->GetPlayerState()) Who = FString::Printf(TEXT("Je kijkt mee met %s"), *TP->GetPlayerName());
		}
		Txt(TEXT("TOESCHOUWER"), Canvas->ClipX * 0.5f, Canvas->ClipY - 120.f * S, Orange, 1.4f, true);
		Txt(Who + TEXT("   |   klik links/rechts = volgende/vorige speler, spatie = vrije camera, M = team kiezen"),
			Canvas->ClipX * 0.5f, Canvas->ClipY - 85.f * S, FLinearColor(0.85f, 0.85f, 0.8f), 0.9f, true);
	}

	DrawTop(GS);
	DrawKillFeed(GS);
	if (AFFGoalState* Goals = Cast<AFFGoalState>(GS)) DrawGoals(PC, Goals);

	double MsgTime;
	const FString& Msg = PC->GetLastMessage(MsgTime);
	if (!Msg.IsEmpty() && FPlatformTime::Seconds() - MsgTime < 5.0)
	{
		Txt(Msg, Canvas->ClipX * 0.5f, Canvas->ClipY * 0.3f, Orange, 1.1f, true);
	}

	if (GS->WinnerTeam != 0)
	{
		const FString W = GS->WinnerTeam == 3 ? TEXT("GELIJKSPEL") : FString::Printf(TEXT("%s WINT DE RONDE"), *GS->GetTeamName(GS->WinnerTeam).ToUpper());
		Txt(W, Canvas->ClipX * 0.5f, Canvas->ClipY * 0.16f, GS->WinnerTeam == 3 ? Orange : TeamColor(GS->WinnerTeam), 2.6f, true);
	}
	if (PC->IsScoreboardHeld() || GS->WinnerTeam != 0) DrawScoreboard(GS);
}

void AFFHUD::DrawCrosshair(AFFCharacter* C)
{
	const float CX = Canvas->ClipX * 0.5f, CY = Canvas->ClipY * 0.5f;
	const FLinearColor Col(0.95f, 0.95f, 0.9f, 0.85f);
	const bool bSniperScope = C->IsAiming() && C->WeaponId == "sniper";
	if (bSniperScope)
	{
		// Eenvoudige kijker: zwarte randen + dunne lijnen
		const float R = Canvas->ClipY * 0.45f;
		DrawRect(FLinearColor::Black, 0, 0, CX - R, Canvas->ClipY);
		DrawRect(FLinearColor::Black, CX + R, 0, Canvas->ClipX - CX - R, Canvas->ClipY);
		DrawLine(CX - R, CY, CX + R, CY, FLinearColor::Black, 1.5f);
		DrawLine(CX, CY - R, CX, CY + R, FLinearColor::Black, 1.5f);
	}
	else if (!C->IsAiming() || !C->IsFirstPerson())
	{
		const FFWeaponDef& D = FFWeapons::Get(C->WeaponId);
		const float Gap = (6.f + D.SpreadHip * 5.f + C->GetVelocity().Size2D() * 0.02f) * S;
		const float Len = 9.f * S;
		// Eerst een donkere rand, anders zie je hem niet op een witte muur
		for (const bool bEdge : { true, false })
		{
			const FLinearColor K = bEdge ? FLinearColor(0, 0, 0, 0.6f) : Col;
			const float E = bEdge ? 1.f : 0.f, T = 2.f + 2.f * E;
			DrawLine(CX - Gap - Len - E, CY, CX - Gap + E, CY, K, T);
			DrawLine(CX + Gap - E, CY, CX + Gap + Len + E, CY, K, T);
			DrawLine(CX, CY - Gap - Len - E, CX, CY - Gap + E, K, T);
			DrawLine(CX, CY + Gap - E, CX, CY + Gap + Len + E, K, T);
		}
	}
	const float H = C->GetHitMarkerAlpha();
	if (H > 0.f)
	{
		const FLinearColor HC = C->WasLastHitHeadshot() ? FLinearColor(1.f, 0.25f, 0.2f, H) : FLinearColor(1, 1, 1, H);
		const float A = 6.f * S, B = 14.f * S;
		DrawLine(CX - B, CY - B, CX - A, CY - A, HC, 2.5f);
		DrawLine(CX + B, CY - B, CX + A, CY - A, HC, 2.5f);
		DrawLine(CX - B, CY + B, CX - A, CY + A, HC, 2.5f);
		DrawLine(CX + B, CY + B, CX + A, CY + A, HC, 2.5f);
	}
	if (C->GetDamageFlash() > 0.f)
	{
		DrawRect(FLinearColor(0.6f, 0.f, 0.f, 0.25f * C->GetDamageFlash()), 0, 0, Canvas->ClipX, Canvas->ClipY);
	}
}

void AFFHUD::DrawStatus(AFFCharacter* C)
{
	const float Y = Canvas->ClipY - 90.f * S;
	// Leven linksonder
	DrawRect(FLinearColor(0, 0, 0, 0.5f), 40 * S, Y, 260 * S, 50 * S);
	const float HP = FMath::Clamp(C->Health / 100.f, 0.f, 1.f);
	DrawRect(HP > 0.3f ? FLinearColor(0.85f, 0.85f, 0.8f, 0.9f) : FLinearColor(1, 0.3f, 0.25f, 0.9f), 48 * S, Y + 34 * S, 244 * S * HP, 8 * S);
	Txt(FString::Printf(TEXT("+ %d"), C->Health), 50 * S, Y + 2 * S, FLinearColor::White, 1.3f);
	if (C->bProne || C->bIsCrouched) Txt(C->bProne ? TEXT("Liggend") : TEXT("Gehurkt"), 50 * S, Y - 24 * S, FLinearColor(0.8f, 0.8f, 0.75f), 0.85f);
	// Munitie rechtsonder
	const FFWeaponDef& D = FFWeapons::Get(C->WeaponId);
	DrawRect(FLinearColor(0, 0, 0, 0.5f), Canvas->ClipX - 340 * S, Y, 300 * S, 50 * S);
	Txt(D.Name.ToString(), Canvas->ClipX - 330 * S, Y + 4 * S, FLinearColor(0.75f, 0.75f, 0.7f), 0.8f);
	Txt(C->bReloading ? FString(TEXT("Herladen...")) : FString::Printf(TEXT("%d / %d"), C->AmmoMag, C->AmmoReserve),
		Canvas->ClipX - 330 * S, Y + 22 * S, C->AmmoMag == 0 ? FLinearColor(1, 0.4f, 0.3f) : FLinearColor::White, 1.1f);
	if (C->AmmoMag == 0 && !C->bReloading)
	{
		Txt(TEXT("R / X = herladen"), Canvas->ClipX * 0.5f, Canvas->ClipY * 0.58f, Orange, 1.f, true);
	}
}

void AFFHUD::DrawTop(AFFGameState* GS)
{
	const float CX = Canvas->ClipX * 0.5f;
	DrawRect(FLinearColor(0, 0, 0, 0.55f), CX - 260 * S, 16 * S, 520 * S, 46 * S);
	Txt(FString::Printf(TEXT("%s  %d"), *GS->Team1Name, GS->Team1Score), CX - 95 * S, 24 * S, Team1Col, 1.1f, true);
	const AFFGoalState* Goals = Cast<AFFGoalState>(GS);
	const int32 T = Goals && Goals->GetPhase() != EFFGoalPhase::Running ? 0 : FMath::CeilToInt(GS->GetRemainingTime());
	Txt(FString::Printf(TEXT("%d:%02d"), T / 60, T % 60), CX, 24 * S, FLinearColor::White, 1.1f, true);
	Txt(FString::Printf(TEXT("%d  %s"), GS->Team2Score, *GS->Team2Name), CX + 95 * S, 24 * S, Team2Col, 1.1f, true);
	Txt(Goals ? FString::Printf(TEXT("%s, tot %d"), *Goals->Info().Name, GS->ScoreLimit) : FString::Printf(TEXT("eerste naar %d kills"), GS->ScoreLimit), CX, 64 * S, FLinearColor(0.7f, 0.7f, 0.65f), 0.7f, true);
}

void AFFHUD::DrawKillFeed(AFFGameState* GS)
{
	const double Now = FPlatformTime::Seconds();
	float Y = 90.f * S;
	for (const TPair<double, FFFKillEvent>& E : GS->KillFeed)
	{
		if (Now - E.Key > 6.0) continue;
		const FFFKillEvent& K = E.Value;
		const FString W = FFWeapons::Get(K.Weapon).Name.ToString();
		const float X = Canvas->ClipX - 520 * S;
		Txt(K.Killer, X, Y, TeamColor(K.KillerTeam), 0.85f);
		Txt(FString::Printf(TEXT("[%s]%s"), *W, K.bHeadshot ? TEXT(" HEADSHOT") : TEXT("")), X + 150 * S, Y, K.bHeadshot ? Orange : FLinearColor(0.8f, 0.8f, 0.75f), 0.85f);
		Txt(K.Victim, X + 380 * S, Y, TeamColor(K.VictimTeam), 0.85f);
		Y += 24.f * S;
	}
}

void AFFHUD::DrawScoreboard(AFFGameState* GS)
{
	const float W = 1100.f * S, X0 = (Canvas->ClipX - W) * 0.5f;
	float Y = 150.f * S;
	DrawRect(FLinearColor(0.01f, 0.01f, 0.01f, 0.82f), X0, Y, W, 760.f * S);
	Y += 14.f * S;
	const AFFGoalState* Goals = Cast<AFFGoalState>(GS);
	const TCHAR* Point = TEXT("Headshots");
	if (Goals) Point = Goals->Mode == FFGoals::Rescue ? TEXT("Gered") : (Goals->Mode == FFGoals::Flag ? TEXT("Vlaggen") : (Goals->Mode == FFGoals::Zones ? TEXT("Zones") : TEXT("Overleefd")));
	const TCHAR* Cols[] = { TEXT("Naam"), TEXT("Kills"), TEXT("Doden"), Point, TEXT("Schade gedaan"), TEXT("Schade gehad"), TEXT("Score"), TEXT("Ping") };
	const float ColX[] = { 0, 330, 410, 500, 620, 770, 910, 1000 };
	for (uint8 Team : { (uint8)1, (uint8)2, (uint8)0 })
	{
		TArray<AFFPlayerState*> List;
		for (APlayerState* P : GS->PlayerArray) if (AFFPlayerState* F = Cast<AFFPlayerState>(P)) if (F->Team == Team) List.Add(F);
		if (Team == 0 && List.Num() == 0) continue;
		List.Sort([](const AFFPlayerState& A, const AFFPlayerState& B) { return A.GetScore() > B.GetScore(); });
		const FString Header = Team == 0 ? FString(TEXT("Toeschouwers"))
			: FString::Printf(TEXT("%s   %d %s   (%d/12)"), *GS->GetTeamName(Team), Team == 1 ? GS->Team1Score : GS->Team2Score, Goals ? TEXT("punten") : TEXT("kills"), List.Num());
		Txt(Header, X0 + 20 * S, Y, TeamColor(Team), 1.1f);
		Y += 30.f * S;
		if (Team != 0)
		{
			for (int32 i = 0; i < 8; i++) Txt(Cols[i], X0 + (20 + ColX[i]) * S, Y, FLinearColor(0.6f, 0.6f, 0.55f), 0.7f);
			Y += 20.f * S;
		}
		for (AFFPlayerState* P : List)
		{
			const bool bMe = P == PlayerOwner->PlayerState;
			if (bMe) DrawRect(FLinearColor(1, 1, 1, 0.06f), X0 + 10 * S, Y - 1 * S, W - 20 * S, 21 * S);
			if (Team == 0)
			{
				Txt(P->GetPlayerName(), X0 + 20 * S, Y, FLinearColor(0.8f, 0.8f, 0.8f), 0.8f);
			}
			else
			{
				const FString V[] = { P->GetPlayerName(), FString::FromInt(P->Kills), FString::FromInt(P->Deaths), FString::FromInt(Goals ? P->Goals : P->Headshots),
					FString::FromInt(P->DamageDealt), FString::FromInt(P->DamageTaken), FString::FromInt((int32)P->GetScore()), FString::FromInt(FMath::RoundToInt(P->GetPingInMilliseconds())) };
				for (int32 i = 0; i < 8; i++) Txt(V[i], X0 + (20 + ColX[i]) * S, Y, bMe ? Orange : FLinearColor(0.9f, 0.9f, 0.88f), 0.8f);
			}
			Y += 21.f * S;
		}
		Y += 16.f * S;
	}
}
