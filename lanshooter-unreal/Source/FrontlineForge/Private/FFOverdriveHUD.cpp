#include "FFHUD.h"
#include "FFArena.h"
#include "FFCharacter.h"
#include "FFOverdrive.h"
#include "FFOverdriveState.h"
#include "FFPlayerController.h"
#include "FFPlayerState.h"
#include "Engine/Canvas.h"
#include "Engine/Engine.h"
#include "Engine/Font.h"

// HUD van Overdrive: leven, pantser, wapenbalk, lopende powerups, meldingen en scorebord.

static const FLinearColor OdAccent(0.95f, 0.62f, 0.18f);
static const FLinearColor OdText(0.92f, 0.9f, 0.85f);
static const FLinearColor OdDim(0.62f, 0.62f, 0.58f);

void AFFHUD::DrawOverdrive(AFFPlayerController* PC, AFFOverdriveState* GS)
{
	const float W = Canvas->ClipX, H = Canvas->ClipY, CX = W * 0.5f;
	const double Now = FPlatformTime::Seconds();
	const TArray<AFFPlayerState*> Rank = GS->Ranking();
	AFFPlayerState* Me = PC->GetPlayerState<AFFPlayerState>();
	AFFCharacter* C = Cast<AFFCharacter>(PC->GetPawn());

	if (C && !C->bDead && !GS->IsPaused())
	{
		DrawCrosshair(C);
		DrawArenaStatus(C);
	}

	// Stand bovenin: jij en je grootste tegenstander
	FString Line = TEXT("OVERDRIVE");
	const int32 Place = Rank.IndexOfByKey(Me);
	if (Place != INDEX_NONE)
	{
		Line = FString::Printf(TEXT("Jij  %d   (%de)"), Me->Kills, Place + 1);
		if (Rank.Num() > 1)
		{
			const AFFPlayerState* Other = Rank[Place == 0 ? 1 : 0];
			Line += FString::Printf(TEXT("     %s  %d"), *Other->GetPlayerName(), Other->Kills);
		}
	}
	else if (Rank.Num() > 0) Line = FString::Printf(TEXT("%s  %d"), *Rank[0]->GetPlayerName(), Rank[0]->Kills);
	const int32 T = FMath::CeilToInt32(GS->GetRemainingTime());
	const FString Clock = GS->bSudden ? FString(TEXT("volgende frag wint")) : FString::Printf(TEXT("%d:%02d   tot %d frags"), T / 60, T % 60, GS->ScoreLimit);
	DrawRect(FLinearColor(0, 0, 0, 0.5f), CX - 260 * S, 14 * S, 520 * S, 66 * S);
	Txt(Line, CX, 20 * S, OdAccent, 1.1f, true);
	Txt(Clock, CX, 50 * S, OdText, 0.8f, true);

	// Wie schakelde wie uit
	float Y = 90.f * S;
	const FString Mine = Me ? Me->GetPlayerName() : FString();
	const auto NameColor = [&Mine](const FString& N) { return N == Mine ? OdAccent : OdText; };
	for (const TPair<double, FFFKillEvent>& E : GS->KillFeed)
	{
		if (Now - E.Key > 6.0) continue;
		const FFFKillEvent& K = E.Value;
		const float X = W - 520 * S;
		DrawRect(FLinearColor(0, 0, 0, 0.5f), X - 12 * S, Y - 1 * S, 512 * S, 23 * S);   // leesbaar op lichte muren
		if (K.Killer.IsEmpty()) Txt(K.Victim + TEXT(" schakelde zichzelf uit"), X, Y, NameColor(K.Victim), 0.85f);
		else
		{
			Txt(K.Killer, X, Y, NameColor(K.Killer), 0.85f);
			Txt(FFOD::WeaponShort(K.Weapon) + (K.bHeadshot ? TEXT(" (hoofd)") : TEXT("")), X + 160 * S, Y, K.bHeadshot ? OdAccent : OdDim, 0.8f);
			Txt(K.Victim, X + 340 * S, Y, NameColor(K.Victim), 0.85f);
		}
		Y += 24.f * S;
	}

	// Meldingen
	const auto Note = [&](const AFFPlayerController::FNote& N, float At, float Scale)
	{
		if (Now >= N.Until || N.Text.IsEmpty()) return;
		const float Fade = FMath::Min(1.f, float(N.Until - Now) * 2.5f);
		float TW = 0.f, TH = 0.f;
		GetTextSize(N.Text, TW, TH, GEngine->GetMediumFont(), Scale * S);
		DrawRect(FLinearColor(0, 0, 0, 0.5f * Fade), CX - TW * 0.5f - 14 * S, At - 3 * S, TW + 28 * S, TH + 6 * S);
		Txt(N.Text, CX, At, N.Color.CopyWithNewOpacity(Fade), Scale, true);
	};
	Note(PC->BigNote, H * 0.18f, PC->BigNote.bBig ? 2.f : 1.3f);
	Note(PC->SmallNote, H * 0.25f, 1.1f);
	double MsgTime;
	const FString& Msg = PC->GetLastMessage(MsgTime);
	if (!Msg.IsEmpty() && Now - MsgTime < 5.0) Txt(Msg, CX, H * 0.3f, OdAccent, 1.1f, true);

	if (GS->IsPaused() || PC->IsScoreboardHeld())
	{
		DrawArenaBoard(GS);
		return;
	}
	if (C && !C->bDead) Note(PC->PickNote, H - 150 * S, 1.05f);
	else if (C)
	{
		DrawRect(FLinearColor(0.25f, 0.f, 0.f, 0.22f), 0, 0, W, H);
		Txt(TEXT("UITGESCHAKELD"), CX, H * 0.46f, FLinearColor(1.f, 0.4f, 0.35f), 2.f, true);
		for (int32 i = GS->KillFeed.Num() - 1; i >= 0; i--)
		{
			const FFFKillEvent& K = GS->KillFeed[i].Value;
			if (K.Victim != Mine) continue;
			if (!K.Killer.IsEmpty()) Txt(TEXT("door ") + K.Killer, CX, H * 0.52f, OdText, 1.f, true);
			break;
		}
	}
	else if (Me && Me->Team == 0)
	{
		const AFFCharacter* Seen = Cast<AFFCharacter>(PC->GetSpectateTarget());
		const APlayerState* SeenPS = Seen ? Seen->GetPlayerState() : nullptr;
		Txt(SeenPS ? TEXT("Je kijkt mee met ") + SeenPS->GetPlayerName() : FString(TEXT("Vrije camera")), CX, H - 110 * S, OdAccent, 1.2f, true);
		Txt(TEXT("klik links/rechts = volgende/vorige speler, spatie = vrije camera, Esc = meedoen"), CX, H - 76 * S, OdText, 0.85f, true);
	}
}

void AFFHUD::DrawArenaStatus(AFFCharacter* C)
{
	const UFFArena* A = C->Arena;
	const float W = Canvas->ClipX, H = Canvas->ClipY;

	// Leven en pantser linksonder
	const float Y = H - 96 * S;
	const FLinearColor HealthCol = C->Health <= 30 ? FLinearColor(1.f, 0.3f, 0.25f) : (C->Health > 100 ? FLinearColor(0.45f, 0.75f, 1.f) : FLinearColor::White);
	const FLinearColor ArmorCol = A->Armor > 0 ? FLinearColor(1.f, 0.8f, 0.3f) : OdDim;
	const auto Box = [&](float X, const TCHAR* Name, int32 Value, const FLinearColor& Col)
	{
		DrawRect(FLinearColor(0, 0, 0, 0.5f), X, Y, 150 * S, 72 * S);
		Txt(FString::FromInt(Value), X + 12 * S, Y + 2 * S, Col, 1.9f);
		Txt(Name, X + 12 * S, Y + 44 * S, OdDim, 0.7f);
		DrawRect(Col, X, Y + 67 * S, 150 * S * FMath::Clamp(Value / 200.f, 0.f, 1.f), 5 * S);
	};
	Box(30 * S, TEXT("LEVEN"), C->Health, HealthCol);
	Box(184 * S, TEXT("PANTSER"), A->Armor, ArmorCol);

	// Wapenbalk
	const float Cell = 118 * S, X0 = W * 0.5f - Cell * FFOD::WeaponCount * 0.5f + (W < 1500 * S ? 90 * S : 0.f);
	for (int32 i = 0; i < FFOD::WeaponCount; i++)
	{
		const FName Id = FFOD::WeaponOrder()[i];
		const bool bHave = A->Owns(i), bCur = C->WeaponId == Id;
		const float X = X0 + i * Cell;
		DrawRect(bCur ? FLinearColor(0.28f, 0.13f, 0.02f, 0.9f) : FLinearColor(0, 0, 0, bHave ? 0.5f : 0.25f), X + 2 * S, H - 86 * S, Cell - 4 * S, 62 * S);
		if (bCur) DrawRect(OdAccent, X + 2 * S, H - 86 * S, Cell - 4 * S, 3 * S);
		const FLinearColor Col = bHave && A->Ammo[i] > 0 ? OdText : FLinearColor(0.55f, 0.55f, 0.55f, 0.6f);
		Txt(FString::Printf(TEXT("%d %s"), i + 1, *FFOD::WeaponShort(Id)), X + Cell * 0.5f, H - 80 * S, Col, 0.75f, true);
		Txt(!bHave ? FString(TEXT("-")) : (i == 0 ? FString(TEXT("altijd")) : FString::FromInt(A->Ammo[i])), X + Cell * 0.5f, H - 56 * S, Col, i == 0 ? 0.8f : 1.1f, true);
	}

	// Lopende powerups met klok
	float PY = H * 0.42f;
	for (int32 k = 0; k < FFOD::PowerCount; k++)
	{
		const float Left = A->PowerLeft(k);
		if (Left <= 0.f) continue;
		const FFODItem* D = FFOD::FindItem(FFOD::PowerId(k));
		DrawRect(FLinearColor(0, 0, 0, 0.5f), 30 * S, PY, 250 * S, 42 * S);
		DrawRect(D->Color, 30 * S, PY + 38 * S, 250 * S * FMath::Clamp(Left / FFOD::PowerTime, 0.f, 1.f), 4 * S);
		Txt(FString::Printf(TEXT("%s  %d"), *D->Name, FMath::CeilToInt32(Left)), 44 * S, PY + 6 * S, D->Color * 0.7f + FLinearColor(0.3f, 0.3f, 0.3f, 0.3f), 1.05f);
		PY += 50 * S;
		// Zachte rand in de kleur; knippert als hij bijna op is
		const float Alpha = Left > 3.f ? 0.35f : 0.15f + 0.35f * FMath::Abs(FMath::Sin(Left * 6.f));
		const FLinearColor Edge = D->Color.CopyWithNewOpacity(Alpha);
		DrawRect(Edge, 0, 0, W, 5 * S);
		DrawRect(Edge, 0, H - 5 * S, W, 5 * S);
		DrawRect(Edge, 0, 0, 5 * S, H);
		DrawRect(Edge, W - 5 * S, 0, 5 * S, H);
	}
}

void AFFHUD::DrawArenaBoard(AFFOverdriveState* GS)
{
	const TArray<AFFPlayerState*> Rank = GS->Ranking();
	const int32 Rows = FMath::Min(Rank.Num(), FFOD::MaxPlayers);
	const float W = 900 * S, H = (130 + Rows * 28) * S, X = (Canvas->ClipX - W) * 0.5f;
	float Y = FMath::Max(96 * S, (Canvas->ClipY - H) * 0.5f);
	const float Bottom = Y + H;
	DrawRect(FLinearColor(0.012f, 0.013f, 0.015f, 0.9f), X, Y, W, H);
	DrawRect(OdAccent, X, Y, W, 3 * S);
	FString Title = TEXT("OVERDRIVE");
	if (GS->IsPaused() && Rows > 0) Title = Rank[0] == PlayerOwner->PlayerState ? FString(TEXT("JIJ WINT!")) : Rank[0]->GetPlayerName().ToUpper() + TEXT(" WINT");
	Txt(Title, X + W * 0.5f, Y + 10 * S, OdAccent, 1.7f, true);
	Y += 62 * S;
	static const TCHAR* Names[] = { TEXT("FRAGS"), TEXT("DOOD"), TEXT("HOOFD"), TEXT("SCHADE"), TEXT("PING") };
	static const float ColX[] = { 440, 540, 640, 745, 845 };
	for (int32 k = 0; k < 5; k++) Txt(Names[k], X + ColX[k] * S, Y, OdDim, 0.7f, true);
	Y += 24 * S;
	for (int32 i = 0; i < Rows; i++)
	{
		const AFFPlayerState* P = Rank[i];
		const FLinearColor Col = P == PlayerOwner->PlayerState ? OdAccent : OdText;
		DrawRect(FFOD::PlayerColor(P->GetPlayerId()), X + 24 * S, Y + 7 * S, 10 * S, 10 * S);
		Txt(FString::Printf(TEXT("%d.  %s"), i + 1, *P->GetPlayerName()), X + 46 * S, Y, Col, 0.95f);
		const int32 V[] = { P->Kills, P->Deaths, P->Headshots, P->DamageDealt, P->IsABot() ? 0 : FMath::RoundToInt32(P->GetPingInMilliseconds()) };
		for (int32 k = 0; k < 5; k++) Txt(FString::FromInt(V[k]), X + ColX[k] * S, Y, Col, 0.95f, true);
		Y += 28 * S;
	}
	if (GS->IsPaused()) Txt(FString::Printf(TEXT("Nieuwe ronde over %d s"), FMath::Max(0, FMath::CeilToInt32(GS->PauseUntil - GS->GetServerWorldTimeSeconds()))), X + W * 0.5f, Bottom - 30 * S, OdDim, 0.8f, true);
}
