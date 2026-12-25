#include "FFMenus.h"
#include "FFPlayerController.h"
#include "FFGameInstance.h"
#include "FFGameState.h"
#include "FFGoals.h"
#include "FFGoalState.h"
#include "FFOverdrive.h"
#include "FFOverdriveState.h"
#include "FFPlayerState.h"
#include "FFCharacter.h"
#include "FFWeapons.h"
#include "Widgets/Input/SButton.h"
#include "Widgets/Input/SEditableTextBox.h"
#include "Widgets/Input/SSlider.h"
#include "Widgets/Input/SCheckBox.h"
#include "Widgets/Text/STextBlock.h"
#include "Widgets/Layout/SBox.h"
#include "Widgets/Layout/SBorder.h"
#include "Widgets/Layout/SWidgetSwitcher.h"
#include "Widgets/Layout/SSpacer.h"
#include "Widgets/Images/SImage.h"
#include "Widgets/Notifications/SProgressBar.h"
#include "Widgets/SBoxPanel.h"
#include "Styling/CoreStyle.h"
#include "Engine/World.h"
#include "Framework/Application/SlateApplication.h"

#define LOCTEXT_NAMESPACE "FFMenus"

const FLinearColor FFUI::Accent(0.95f, 0.62f, 0.18f);

FSlateFontInfo FFUI::Font(int32 Size, bool bBold)
{
	return FCoreStyle::GetDefaultFontStyle(bBold ? "Bold" : "Regular", Size);
}

const FSlateBrush* FFUI::White() { return FCoreStyle::Get().GetBrush("WhiteBrush"); }

TSharedRef<SWidget> FFUI::Button(const FText& Label, FSimpleDelegate OnClick, int32 Size)
{
	return SNew(SBox).MinDesiredWidth(320.f).Padding(FMargin(0, 4))
	[
		SNew(SButton)
		.ContentPadding(FMargin(22.f, 9.f))
		.ButtonColorAndOpacity(FLinearColor(0.12f, 0.12f, 0.11f, 0.95f))
		.OnClicked_Lambda([OnClick]() { OnClick.ExecuteIfBound(); return FReply::Handled(); })
		[
			SNew(STextBlock).Text(Label).Font(Font(Size, true)).ColorAndOpacity(FLinearColor(0.92f, 0.9f, 0.85f))
		]
	];
}

TSharedRef<SWidget> FFUI::Title(const FText& Text, int32 Size)
{
	return SNew(STextBlock).Text(Text).Font(Font(Size, true)).ColorAndOpacity(Accent).ShadowOffset(FVector2D(2, 2));
}

TSharedRef<SWidget> FFUI::Panel(TSharedRef<SWidget> Content, float Opacity)
{
	return SNew(SBorder)
		.BorderImage(White())
		.BorderBackgroundColor(FLinearColor(0.02f, 0.02f, 0.02f, Opacity))
		.Padding(FMargin(36.f, 28.f))
		[ Content ];
}

static UFFGameInstance* GI(const TWeakObjectPtr<AFFPlayerController>& PC)
{
	return PC.IsValid() ? PC->GetGameInstance<UFFGameInstance>() : nullptr;
}

static TSharedRef<SWidget> Label(const FText& T, int32 Size = 18, FLinearColor C = FLinearColor(0.85f, 0.85f, 0.82f))
{
	return SNew(STextBlock).Text(T).Font(FFUI::Font(Size)).ColorAndOpacity(C).AutoWrapText(true);
}

static TSharedRef<SWidget> LabelDyn(TFunction<FText()> Fn, int32 Size = 18, FLinearColor C = FLinearColor(0.85f, 0.85f, 0.82f))
{
	return SNew(STextBlock).Text_Lambda([Fn]() { return Fn(); }).Font(FFUI::Font(Size)).ColorAndOpacity(C).AutoWrapText(true);
}

// =================================================================== instellingen

void SFFSettings::Construct(const FArguments& Args)
{
	Owner = Args._Owner;
	FSimpleDelegate OnBack = Args._OnBack;
	TWeakObjectPtr<AFFPlayerController> O = Owner;

	auto Slider = [this, O](const FText& Name, float Min, float Max, TFunction<float&(UFFSaveGame*)> Field, TFunction<FText(float)> Fmt) -> TSharedRef<SWidget>
	{
		return SNew(SHorizontalBox)
			+ SHorizontalBox::Slot().FillWidth(0.4f).VAlign(VAlign_Center)[ Label(Name) ]
			+ SHorizontalBox::Slot().FillWidth(0.45f).VAlign(VAlign_Center)
			[
				SNew(SSlider)
				.Value_Lambda([O, Field, Min, Max]() { UFFGameInstance* G = GI(O); return G ? (Field(G->Profile()) - Min) / (Max - Min) : 0.f; })
				.OnValueChanged_Lambda([this, O, Field, Min, Max](float V) { if (UFFGameInstance* G = GI(O)) { Field(G->Profile()) = Min + V * (Max - Min); Changed(); } })
			]
			+ SHorizontalBox::Slot().FillWidth(0.15f).VAlign(VAlign_Center).Padding(10, 0)
			[ LabelDyn([O, Field, Fmt]() { UFFGameInstance* G = GI(O); return G ? Fmt(Field(G->Profile())) : FText(); }) ];
	};
	auto Check = [this, O](const FText& Name, TFunction<bool&(UFFSaveGame*)> Field) -> TSharedRef<SWidget>
	{
		return SNew(SHorizontalBox)
			+ SHorizontalBox::Slot().FillWidth(0.4f).VAlign(VAlign_Center)[ Label(Name) ]
			+ SHorizontalBox::Slot().FillWidth(0.6f).VAlign(VAlign_Center)
			[
				SNew(SCheckBox)
				.IsChecked_Lambda([O, Field]() { UFFGameInstance* G = GI(O); return G && Field(G->Profile()) ? ECheckBoxState::Checked : ECheckBoxState::Unchecked; })
				.OnCheckStateChanged_Lambda([this, O, Field](ECheckBoxState S) { if (UFFGameInstance* G = GI(O)) { Field(G->Profile()) = S == ECheckBoxState::Checked; Changed(); } })
			];
	};
	auto Num = [](float V) { return FText::AsNumber(FMath::RoundToInt(V)); };
	auto Dec = [](float V) { return FText::FromString(FString::Printf(TEXT("%.2f"), V)); };

	ChildSlot
	[
		FFUI::Panel(
			SNew(SBox).WidthOverride(760.f)
			[
				SNew(SVerticalBox)
				+ SVerticalBox::Slot().AutoHeight().Padding(0, 0, 0, 16)[ FFUI::Title(LOCTEXT("settings", "INSTELLINGEN"), 32) ]
				+ SVerticalBox::Slot().AutoHeight().Padding(0, 4)
				[
					SNew(SHorizontalBox)
					+ SHorizontalBox::Slot().FillWidth(0.4f).VAlign(VAlign_Center)[ Label(LOCTEXT("quality", "Grafische kwaliteit")) ]
					+ SHorizontalBox::Slot().AutoWidth()[ FFUI::Button(LOCTEXT("prev", "<"), FSimpleDelegate::CreateLambda([this, O]() { if (UFFGameInstance* G = GI(O)) { G->Profile()->Quality = (G->Profile()->Quality + 2) % 3; Changed(); } }), 18) ]
					+ SHorizontalBox::Slot().FillWidth(0.3f).VAlign(VAlign_Center).HAlign(HAlign_Center)
					[
						LabelDyn([O]() {
							UFFGameInstance* G = GI(O);
							const int32 Q = G ? G->Profile()->Quality : 0;
							return Q == 0 ? LOCTEXT("low", "Laag") : (Q == 1 ? LOCTEXT("mid", "Midden") : LOCTEXT("high", "Hoog"));
						}, 20, FFUI::Accent)
					]
				]
				+ SVerticalBox::Slot().AutoHeight().Padding(0, 6)[ Slider(LOCTEXT("res", "Resolutie (%)"), 50.f, 100.f, [](UFFSaveGame* S) -> float& { return S->ResolutionScale; }, Num) ]
				+ SVerticalBox::Slot().AutoHeight().Padding(0, 6)[ Slider(LOCTEXT("fov", "Beeldhoek (FOV)"), 70.f, 110.f, [](UFFSaveGame* S) -> float& { return S->Fov; }, Num) ]
				+ SVerticalBox::Slot().AutoHeight().Padding(0, 6)[ Slider(LOCTEXT("mouse", "Muisgevoeligheid"), 0.1f, 3.f, [](UFFSaveGame* S) -> float& { return S->MouseSensitivity; }, Dec) ]
				+ SVerticalBox::Slot().AutoHeight().Padding(0, 6)[ Slider(LOCTEXT("pad", "Controller-gevoeligheid"), 0.2f, 3.f, [](UFFSaveGame* S) -> float& { return S->PadSensitivity; }, Dec) ]
				+ SVerticalBox::Slot().AutoHeight().Padding(0, 6)[ Slider(LOCTEXT("vol", "Volume"), 0.f, 1.f, [](UFFSaveGame* S) -> float& { return S->Volume; }, Dec) ]
				+ SVerticalBox::Slot().AutoHeight().Padding(0, 6)[ Check(LOCTEXT("invert", "Y-as omkeren"), [](UFFSaveGame* S) -> bool& { return S->bInvertY; }) ]
				+ SVerticalBox::Slot().AutoHeight().Padding(0, 6)[ Check(LOCTEXT("full", "Volledig scherm"), [](UFFSaveGame* S) -> bool& { return S->bFullscreen; }) ]
				+ SVerticalBox::Slot().AutoHeight().Padding(0, 6)[ Check(LOCTEXT("tp", "Start in 3e persoon (V wisselt)"), [](UFFSaveGame* S) -> bool& { return S->bStartThirdPerson; }) ]
				+ SVerticalBox::Slot().AutoHeight().Padding(0, 16, 0, 0)[ FFUI::Button(LOCTEXT("back", "Terug"), OnBack) ]
			]
		)
	];
}

void SFFSettings::Changed()
{
	UFFGameInstance* G = GI(Owner);
	if (!G) return;
	G->SaveProfile();
	G->ApplyGraphics();
	if (Owner.IsValid()) Owner->ApplySettingsToPawn(Cast<AFFCharacter>(Owner->GetPawn()));
}

// =================================================================== hoofdmenu

void SFFMainMenu::Construct(const FArguments& Args)
{
	Owner = Args._Owner;
	ChildSlot
	[
		SNew(SHorizontalBox)
		+ SHorizontalBox::Slot().AutoWidth().Padding(70.f, 60.f).VAlign(VAlign_Center)
		[
			SAssignNew(Switcher, SWidgetSwitcher)
			+ SWidgetSwitcher::Slot()[ BuildHome() ]
			+ SWidgetSwitcher::Slot()[ BuildMultiplayer() ]
			+ SWidgetSwitcher::Slot()[ BuildCharacter() ]
			+ SWidgetSwitcher::Slot()[ SNew(SFFSettings).Owner(Owner).OnBack(FSimpleDelegate::CreateLambda([this]() { Page(0); })) ]
			+ SWidgetSwitcher::Slot()[ BuildAdmin() ]
		]
		+ SHorizontalBox::Slot().FillWidth(1.f)[ SNew(SSpacer) ]
	];
}

void SFFMainMenu::Page(int32 Index)
{
	if (Switcher.IsValid()) ShowPage(Switcher, Index);
}

TSharedRef<SWidget> SFFMainMenu::BuildHome()
{
	TWeakObjectPtr<AFFPlayerController> O = Owner;
	return FFUI::Panel(
		SNew(SVerticalBox)
		+ SVerticalBox::Slot().AutoHeight()[ FFUI::Title(LOCTEXT("title", "FRONTLINE FORGE"), 52) ]
		+ SVerticalBox::Slot().AutoHeight().Padding(0, 0, 0, 24)[ Label(LOCTEXT("sub", "LAN-shooter  |  Unreal-versie  |  tot 12 tegen 12"), 16, FLinearColor(0.6f, 0.6f, 0.58f)) ]
		+ SVerticalBox::Slot().AutoHeight().Padding(0, 0, 0, 10)[ OptionRow(LOCTEXT("map", "Map"),
			[O]() { UFFGameInstance* G = GI(O); return G ? G->CurrentMapName() : FText(); },
			[O](int32 D) { if (UFFGameInstance* G = GI(O)) G->StepMap(D); }) ]
		+ SVerticalBox::Slot().AutoHeight()[ FFUI::Button(LOCTEXT("play", "Spelen"), FSimpleDelegate::CreateLambda([O]() { if (UFFGameInstance* G = GI(O)) G->PlaySolo(); })) ]
		+ SVerticalBox::Slot().AutoHeight().Padding(0, 10, 0, 2)[ OptionRow(LOCTEXT("mode", "Modus"),
			[O]() { UFFGameInstance* G = GI(O); return G ? FText::FromString(G->CurrentMode().Name) : FText(); },
			[O](int32 D) { if (UFFGameInstance* G = GI(O)) G->StepMode(D); }) ]
		+ SVerticalBox::Slot().AutoHeight()[ SNew(SBox).WidthOverride(470.f).HeightOverride(44.f)
			[ LabelDyn([O]() { UFFGameInstance* G = GI(O); return G ? FText::FromString(G->CurrentMode().Info) : FText(); }, 14, FLinearColor(0.6f, 0.6f, 0.58f)) ] ]
		+ SVerticalBox::Slot().AutoHeight().Padding(0, 0, 0, 10)[ FFUI::Button(LOCTEXT("bots", "Deze modus spelen tegen bots"), FSimpleDelegate::CreateLambda([O]() { if (UFFGameInstance* G = GI(O)) G->PlayBots(); })) ]
		+ SVerticalBox::Slot().AutoHeight()[ FFUI::Button(LOCTEXT("mp", "Multiplayer"), FSimpleDelegate::CreateLambda([this]() { Page(1); })) ]
		+ SVerticalBox::Slot().AutoHeight()[ FFUI::Button(LOCTEXT("char", "Karakter"), FSimpleDelegate::CreateLambda([this]() { Page(2); })) ]
		+ SVerticalBox::Slot().AutoHeight()[ FFUI::Button(LOCTEXT("set", "Instellingen"), FSimpleDelegate::CreateLambda([this]() { Page(3); })) ]
		+ SVerticalBox::Slot().AutoHeight()[ FFUI::Button(LOCTEXT("admin", "Admin"), FSimpleDelegate::CreateLambda([this]() { bAdminUnlocked = false; AdminStatus = FText(); Page(4); })) ]
		+ SVerticalBox::Slot().AutoHeight()[ FFUI::Button(LOCTEXT("quit", "Afsluiten"), FSimpleDelegate::CreateLambda([O]() { if (O.IsValid()) O->ConsoleCommand(TEXT("quit")); })) ]
	);
}

TSharedRef<SWidget> SFFMainMenu::BuildMultiplayer()
{
	TWeakObjectPtr<AFFPlayerController> O = Owner;
	UFFGameInstance* G = GI(O);
	const FString Last = G ? G->Profile()->LastServer : TEXT("127.0.0.1");
	const FString Name = G ? G->Profile()->PlayerName : TEXT("");
	return FFUI::Panel(
		SNew(SBox).WidthOverride(560.f)
		[
			SNew(SVerticalBox)
			+ SVerticalBox::Slot().AutoHeight().Padding(0, 0, 0, 16)[ FFUI::Title(LOCTEXT("mpT", "MULTIPLAYER"), 32) ]
			+ SVerticalBox::Slot().AutoHeight()[ Label(LOCTEXT("name", "Je naam")) ]
			+ SVerticalBox::Slot().AutoHeight().Padding(0, 4, 0, 12)[ SAssignNew(NameBox, SEditableTextBox).Text(FText::FromString(Name)).Font(FFUI::Font(20)) ]
			+ SVerticalBox::Slot().AutoHeight()[ Label(LOCTEXT("addr", "Server-adres (IP, poort 8832 gaat vanzelf)")) ]
			+ SVerticalBox::Slot().AutoHeight().Padding(0, 4, 0, 16)[ SAssignNew(AddressBox, SEditableTextBox).Text(FText::FromString(Last)).Font(FFUI::Font(20)) ]
			+ SVerticalBox::Slot().AutoHeight()[ FFUI::Button(LOCTEXT("connect", "Verbinden"), FSimpleDelegate::CreateLambda([this, O]()
			{
				if (UFFGameInstance* G2 = GI(O))
				{
					const FString N = NameBox->GetText().ToString().TrimStartAndEnd().Left(20);
					if (!N.IsEmpty()) G2->Profile()->PlayerName = N;
					G2->SaveProfile();
					G2->JoinServer(AddressBox->GetText().ToString());
				}
			})) ]
			+ SVerticalBox::Slot().AutoHeight()[ FFUI::Button(LOCTEXT("host", "Zelf hosten (anderen verbinden met jouw IP)"), FSimpleDelegate::CreateLambda([O]() { if (UFFGameInstance* G2 = GI(O)) G2->HostGame(); }), 18) ]
			+ SVerticalBox::Slot().AutoHeight()[ FFUI::Button(LOCTEXT("back", "Terug"), FSimpleDelegate::CreateLambda([this]() { Page(0); })) ]
		]
	);
}

TSharedRef<SWidget> SFFMainMenu::OptionRow(const FText& Name, TFunction<FText()> Value, TFunction<void(int32)> Step)
{
	return SNew(SHorizontalBox)
		+ SHorizontalBox::Slot().FillWidth(0.38f).VAlign(VAlign_Center)[ Label(Name) ]
		+ SHorizontalBox::Slot().AutoWidth()[ SNew(SButton).ContentPadding(FMargin(14, 4)).OnClicked_Lambda([Step]() { Step(-1); return FReply::Handled(); })[ SNew(STextBlock).Text(LOCTEXT("l", "<")).Font(FFUI::Font(18, true)) ] ]
		+ SHorizontalBox::Slot().FillWidth(0.4f).HAlign(HAlign_Center).VAlign(VAlign_Center)[ LabelDyn(Value, 18, FFUI::Accent) ]
		+ SHorizontalBox::Slot().AutoWidth()[ SNew(SButton).ContentPadding(FMargin(14, 4)).OnClicked_Lambda([Step]() { Step(1); return FReply::Handled(); })[ SNew(STextBlock).Text(LOCTEXT("r", ">")).Font(FFUI::Font(18, true)) ] ];
}

TSharedRef<SWidget> SFFMainMenu::BuildCharacter()
{
	TWeakObjectPtr<AFFPlayerController> O = Owner;
	auto Look = [O]() -> FFFCharacterLook* { UFFGameInstance* G = GI(O); return G ? &G->Profile()->Look : nullptr; };
	auto Cycle = [](uint8& V, int32 D, int32 N) { V = (uint8)((V + D + N) % N); };
	auto Swatch = [Look](int32 Which) -> TSharedRef<SWidget>
	{
		return SNew(SBox).WidthOverride(46).HeightOverride(46).Padding(3)
		[
			SNew(SImage).Image(FFUI::White()).ColorAndOpacity_Lambda([Look, Which]()
			{
				FFFCharacterLook* L = Look();
				if (!L) return FSlateColor(FLinearColor::Black);
				if (Which == 3) return FSlateColor(FFFCharacterLook::SkinColors()[L->Skin]);
				// Lineaire kleuren lichter tonen zodat je ze kunt onderscheiden
				return FSlateColor(FFFCharacterLook::CamoSets()[L->Camo][Which] * 2.2f);
			})
		];
	};
	UFFGameInstance* G = GI(O);
	return FFUI::Panel(
		SNew(SBox).WidthOverride(700.f)
		[
			SNew(SVerticalBox)
			+ SVerticalBox::Slot().AutoHeight().Padding(0, 0, 0, 12)[ FFUI::Title(LOCTEXT("charT", "KARAKTER"), 32) ]
			+ SVerticalBox::Slot().AutoHeight()[ Label(LOCTEXT("name2", "Naam")) ]
			+ SVerticalBox::Slot().AutoHeight().Padding(0, 4, 0, 10)
			[
				SNew(SEditableTextBox).Text(FText::FromString(G ? G->Profile()->PlayerName : TEXT(""))).Font(FFUI::Font(20))
				.OnTextChanged_Lambda([O](const FText& T) { if (UFFGameInstance* G2 = GI(O)) G2->Profile()->PlayerName = T.ToString().Left(20); })
			]
			+ SVerticalBox::Slot().AutoHeight().Padding(0, 3)[ OptionRow(LOCTEXT("skin", "Huidskleur"),
				[Look]() { FFFCharacterLook* L = Look(); return FText::AsNumber(L ? L->Skin + 1 : 1); },
				[Look, Cycle](int32 D) { if (FFFCharacterLook* L = Look()) Cycle(L->Skin, D, FFFCharacterLook::SkinColors().Num()); }) ]
			+ SVerticalBox::Slot().AutoHeight().Padding(0, 3)[ OptionRow(LOCTEXT("camo", "Camouflage"),
				[Look]() { FFFCharacterLook* L = Look(); return L ? FFFCharacterLook::CamoNames()[L->Camo] : FText(); },
				[Look, Cycle](int32 D) { if (FFFCharacterLook* L = Look()) Cycle(L->Camo, D, FFFCharacterLook::CamoSets().Num()); }) ]
			+ SVerticalBox::Slot().AutoHeight().Padding(0, 3)[ OptionRow(LOCTEXT("head", "Hoofddeksel"),
				[Look]() { FFFCharacterLook* L = Look(); return L ? FFFCharacterLook::HeadgearNames()[L->Headgear] : FText(); },
				[Look, Cycle](int32 D) { if (FFFCharacterLook* L = Look()) Cycle(L->Headgear, D, 4); }) ]
			+ SVerticalBox::Slot().AutoHeight().Padding(0, 3)[ OptionRow(LOCTEXT("build", "Bouw"),
				[Look]() { FFFCharacterLook* L = Look(); return L ? FFFCharacterLook::BuildNames()[L->Build] : FText(); },
				[Look, Cycle](int32 D) { if (FFFCharacterLook* L = Look()) Cycle(L->Build, D, 3); }) ]
			+ SVerticalBox::Slot().AutoHeight().Padding(0, 3)[ OptionRow(LOCTEXT("vest", "Vest"),
				[Look]() { FFFCharacterLook* L = Look(); return L && L->bVest ? LOCTEXT("yes", "Aan") : LOCTEXT("no", "Uit"); },
				[Look](int32) { if (FFFCharacterLook* L = Look()) L->bVest = !L->bVest; }) ]
			+ SVerticalBox::Slot().AutoHeight().Padding(0, 3)[ OptionRow(LOCTEXT("gloves", "Handschoenen"),
				[Look]() { FFFCharacterLook* L = Look(); return L && L->bGloves ? LOCTEXT("yes", "Aan") : LOCTEXT("no", "Uit"); },
				[Look](int32) { if (FFFCharacterLook* L = Look()) L->bGloves = !L->bGloves; }) ]
			+ SVerticalBox::Slot().AutoHeight().Padding(0, 3)[ OptionRow(LOCTEXT("knee", "Kniebeschermers"),
				[Look]() { FFFCharacterLook* L = Look(); return L && L->bKneepads ? LOCTEXT("yes", "Aan") : LOCTEXT("no", "Uit"); },
				[Look](int32) { if (FFFCharacterLook* L = Look()) L->bKneepads = !L->bKneepads; }) ]
			+ SVerticalBox::Slot().AutoHeight().Padding(0, 12, 0, 4)
			[
				SNew(SHorizontalBox)
				+ SHorizontalBox::Slot().AutoWidth().VAlign(VAlign_Center).Padding(0, 0, 12, 0)[ Label(LOCTEXT("colors", "Kleuren:")) ]
				+ SHorizontalBox::Slot().AutoWidth()[ Swatch(0) ]
				+ SHorizontalBox::Slot().AutoWidth()[ Swatch(1) ]
				+ SHorizontalBox::Slot().AutoWidth()[ Swatch(2) ]
				+ SHorizontalBox::Slot().AutoWidth()[ Swatch(3) ]
			]
			+ SVerticalBox::Slot().AutoHeight()[ Label(LOCTEXT("prevnote", "Je ziet je soldaat in het spel met V (3e persoon)."), 14, FLinearColor(0.55f, 0.55f, 0.52f)) ]
			+ SVerticalBox::Slot().AutoHeight().Padding(0, 12, 0, 0)[ FFUI::Button(LOCTEXT("saveback", "Opslaan en terug"), FSimpleDelegate::CreateLambda([this, O]()
			{
				if (UFFGameInstance* G2 = GI(O)) { G2->Profile()->Look.Sanitize(); G2->SaveProfile(); }
				Page(0);
			})) ]
		]
	);
}

TSharedRef<SWidget> SFFMainMenu::BuildAdmin()
{
	TWeakObjectPtr<AFFPlayerController> O = Owner;
	UFFGameInstance* G = GI(O);
	auto Field = [O](const FText& Name, TFunction<FString&(UFFSaveGame*)> Get, bool bPassword) -> TSharedRef<SWidget>
	{
		UFFGameInstance* G2 = GI(O);
		return SNew(SHorizontalBox)
			+ SHorizontalBox::Slot().FillWidth(0.4f).VAlign(VAlign_Center)[ Label(Name) ]
			+ SHorizontalBox::Slot().FillWidth(0.6f)
			[
				SNew(SEditableTextBox).IsPassword(bPassword).Font(FFUI::Font(18))
				.Text(FText::FromString(G2 ? Get(G2->Profile()) : FString()))
				.OnTextChanged_Lambda([O, Get](const FText& T) { if (UFFGameInstance* G3 = GI(O)) Get(G3->Profile()) = T.ToString().Left(32); })
			];
	};

	return FFUI::Panel(
		SNew(SBox).WidthOverride(680.f)
		[
			SNew(SVerticalBox)
			+ SVerticalBox::Slot().AutoHeight().Padding(0, 0, 0, 12)[ FFUI::Title(LOCTEXT("adminT", "ADMIN"), 32) ]
			+ SVerticalBox::Slot().AutoHeight()
			[
				SNew(SWidgetSwitcher)
				.WidgetIndex_Lambda([this, O]() { UFFGameInstance* G2 = GI(O); return !G2 || !G2->HasAdminPassword() ? 0 : (bAdminUnlocked ? 2 : 1); })
				// 0: eerste keer: wachtwoord kiezen
				+ SWidgetSwitcher::Slot()
				[
					SNew(SVerticalBox)
					+ SVerticalBox::Slot().AutoHeight()[ Label(LOCTEXT("first", "Kies een admin-wachtwoord voor deze pc.")) ]
					+ SVerticalBox::Slot().AutoHeight().Padding(0, 6)[ SAssignNew(AdminPassBox, SEditableTextBox).IsPassword(true).Font(FFUI::Font(20)).HintText(LOCTEXT("pw", "Wachtwoord")) ]
					+ SVerticalBox::Slot().AutoHeight().Padding(0, 6)[ SAssignNew(AdminPassBox2, SEditableTextBox).IsPassword(true).Font(FFUI::Font(20)).HintText(LOCTEXT("pw2", "Nog een keer")) ]
					+ SVerticalBox::Slot().AutoHeight()[ FFUI::Button(LOCTEXT("savepw", "Opslaan"), FSimpleDelegate::CreateLambda([this, O]()
					{
						const FString A = AdminPassBox->GetText().ToString(), B = AdminPassBox2->GetText().ToString();
						if (A.Len() < 4) { AdminStatus = LOCTEXT("short", "Minimaal 4 tekens."); return; }
						if (A != B) { AdminStatus = LOCTEXT("nomatch", "De wachtwoorden zijn niet gelijk."); return; }
						if (UFFGameInstance* G2 = GI(O)) G2->SetAdminPassword(A);
						bAdminUnlocked = true;
						AdminStatus = FText();
					})) ]
				]
				// 1: inloggen
				+ SWidgetSwitcher::Slot()
				[
					SNew(SVerticalBox)
					+ SVerticalBox::Slot().AutoHeight().Padding(0, 6)[ SNew(SEditableTextBox).IsPassword(true).Font(FFUI::Font(20)).HintText(LOCTEXT("pw", "Wachtwoord"))
						.OnTextCommitted_Lambda([this, O](const FText& T, ETextCommit::Type)
						{
							UFFGameInstance* G2 = GI(O);
							bAdminUnlocked = G2 && G2->CheckAdminPassword(T.ToString());
							AdminStatus = bAdminUnlocked ? FText() : LOCTEXT("wrong", "Fout wachtwoord.");
						}) ]
					+ SVerticalBox::Slot().AutoHeight()[ Label(LOCTEXT("enter", "Typ je wachtwoord en druk op Enter."), 14, FLinearColor(0.55f, 0.55f, 0.52f)) ]
				]
				// 2: instellingen voor je eigen server
				+ SWidgetSwitcher::Slot()
				[
					SNew(SVerticalBox)
					+ SVerticalBox::Slot().AutoHeight().Padding(0, 4)[ Field(LOCTEXT("t1", "Naam Team 1"), [](UFFSaveGame* S) -> FString& { return S->HostTeam1; }, false) ]
					+ SVerticalBox::Slot().AutoHeight().Padding(0, 4)[ Field(LOCTEXT("t2", "Naam Team 2"), [](UFFSaveGame* S) -> FString& { return S->HostTeam2; }, false) ]
					+ SVerticalBox::Slot().AutoHeight().Padding(0, 4)[ Field(LOCTEXT("srvpw", "Wachtwoord dedicated server"), [](UFFSaveGame* S) -> FString& { return S->AdminServerPassword; }, true) ]
					+ SVerticalBox::Slot().AutoHeight().Padding(0, 6)[ Label(LOCTEXT("adminhelp", "In een spel: Esc > Admin voor teamnamen, kicken, speler verplaatsen en ronde herstarten. Op de dedicated server geldt het wachtwoord uit LANSHOOTER_ADMIN_PASSWORD."), 14, FLinearColor(0.6f, 0.6f, 0.58f)) ]
					+ SVerticalBox::Slot().AutoHeight()[ FFUI::Button(LOCTEXT("hostnow", "Server hosten met deze teamnamen"), FSimpleDelegate::CreateLambda([O]() { if (UFFGameInstance* G2 = GI(O)) { G2->SaveProfile(); G2->HostGame(); } }), 18) ]
					+ SVerticalBox::Slot().AutoHeight()[ FFUI::Button(LOCTEXT("resetpw", "Admin-wachtwoord wijzigen"), FSimpleDelegate::CreateLambda([O]() { if (UFFGameInstance* G2 = GI(O)) { G2->Profile()->AdminHash.Empty(); G2->SaveProfile(); } }), 18) ]
				]
			]
			+ SVerticalBox::Slot().AutoHeight().Padding(0, 6)[ LabelDyn([this]() { return AdminStatus; }, 16, FLinearColor(1.f, 0.4f, 0.3f)) ]
			+ SVerticalBox::Slot().AutoHeight()[ FFUI::Button(LOCTEXT("back", "Terug"), FSimpleDelegate::CreateLambda([this, O]() { if (UFFGameInstance* G2 = GI(O)) G2->SaveProfile(); Page(0); })) ]
		]
	);
}

// =================================================================== team + wapen

void SFFPrematch::Construct(const FArguments& Args)
{
	Owner = Args._Owner;
	TWeakObjectPtr<AFFPlayerController> O = Owner;
	UFFGameInstance* G = GI(O);
	ChosenWeapon = G ? G->Profile()->LastWeapon : FFWeapons::Default();

	TSharedRef<SHorizontalBox> Cards = SNew(SHorizontalBox);
	for (int32 i = 0; i < FFWeapons::All().Num(); i++)
	{
		Cards->AddSlot().FillWidth(1.f).Padding(6.f)[ WeaponCard(i) ];
	}

	ChildSlot.HAlign(HAlign_Center).VAlign(VAlign_Center)
	[
		SAssignNew(Switcher, SWidgetSwitcher)
		+ SWidgetSwitcher::Slot()
		[
			FFUI::Panel(
				SNew(SBox).WidthOverride(820.f)
				[
					SNew(SVerticalBox)
					+ SVerticalBox::Slot().AutoHeight().Padding(0, 0, 0, 14)[ FFUI::Title(LOCTEXT("pickteam", "KIES JE TEAM"), 34) ]
					+ SVerticalBox::Slot().AutoHeight().Padding(6, 0, 6, 8)
					[
						LabelDyn([O]()
						{
							// Leeg in de gewone teammodus
							const AFFGoalState* GS = O.IsValid() && O->GetWorld() ? O->GetWorld()->GetGameState<AFFGoalState>() : nullptr;
							return GS ? FText::FromString(GS->Info().Name + TEXT(": ") + GS->Info().Info) : FText();
						}, 16, FFUI::Accent)
					]
					+ SVerticalBox::Slot().AutoHeight()
					[
						SNew(SHorizontalBox)
						+ SHorizontalBox::Slot().FillWidth(1.f).Padding(6)[ TeamButton(1) ]
						+ SHorizontalBox::Slot().FillWidth(1.f).Padding(6)[ TeamButton(2) ]
					]
					+ SVerticalBox::Slot().AutoHeight().Padding(6)[ TeamButton(0) ]
					+ SVerticalBox::Slot().AutoHeight().Padding(6, 14, 6, 2)[ Label(LOCTEXT("tnhelp", "Teamnaam kiezen (mag alleen zolang je team nog 'Team 1' of 'Team 2' heet):"), 15) ]
					+ SVerticalBox::Slot().AutoHeight().Padding(6, 2)[ SAssignNew(TeamNameBox, SEditableTextBox).Font(FFUI::Font(18)).HintText(LOCTEXT("tnhint", "Leeg laten = niets veranderen")) ]
				]
			)
		]
		+ SWidgetSwitcher::Slot()
		[
			FFUI::Panel(
				SNew(SBox).WidthOverride(1200.f)
				[
					SNew(SVerticalBox)
					+ SVerticalBox::Slot().AutoHeight().Padding(0, 0, 0, 14)[ FFUI::Title(LOCTEXT("pickweapon", "KIES JE WAPEN"), 34) ]
					+ SVerticalBox::Slot().AutoHeight()[ Cards ]
					+ SVerticalBox::Slot().AutoHeight().Padding(6, 12, 6, 0)[ FFUI::Button(LOCTEXT("backteam", "Terug naar teamkeuze"), FSimpleDelegate::CreateLambda([this]() { ShowPage(Switcher, 0); }), 18) ]
				]
			)
		]
	];
}

TSharedRef<SWidget> SFFPrematch::TeamButton(uint8 Team)
{
	TWeakObjectPtr<AFFPlayerController> O = Owner;
	return SNew(SButton)
		.ContentPadding(FMargin(20, 16))
		.ButtonColorAndOpacity(Team == 1 ? FLinearColor(0.15f, 0.25f, 0.5f) : (Team == 2 ? FLinearColor(0.5f, 0.15f, 0.12f) : FLinearColor(0.15f, 0.15f, 0.15f)))
		.OnClicked_Lambda([this, O, Team]()
		{
			if (!O.IsValid()) return FReply::Handled();
			ChosenTeam = Team;
			O->ServerRequestTeam(Team);
			const FString TN = TeamNameBox.IsValid() ? TeamNameBox->GetText().ToString().TrimStartAndEnd() : FString();
			if (Team != 0 && !TN.IsEmpty()) O->ServerSetTeamName(Team, TN);
			if (Team == 0) O->ShowScreen(EFFScreen::None);
			else ShowPage(Switcher, 1);
			return FReply::Handled();
		})
		[
			SNew(SVerticalBox)
			+ SVerticalBox::Slot().AutoHeight().HAlign(HAlign_Center)
			[
				LabelDyn([O, Team]()
				{
					const AFFGameState* GS = O.IsValid() && O->GetWorld() ? O->GetWorld()->GetGameState<AFFGameState>() : nullptr;
					if (Team == 0) return LOCTEXT("spec", "Toeschouwen");
					return FText::FromString(GS ? GS->GetTeamName(Team) : FString::Printf(TEXT("Team %d"), Team));
				}, 26, FLinearColor::White)
			]
			+ SVerticalBox::Slot().AutoHeight().HAlign(HAlign_Center)
			[
				LabelDyn([O, Team]()
				{
					if (Team == 0) return LOCTEXT("specinfo", "Kijk mee met muisklik links/rechts");
					const AFFGameState* GS = O.IsValid() && O->GetWorld() ? O->GetWorld()->GetGameState<AFFGameState>() : nullptr;
					int32 N = 0;
					if (GS) for (APlayerState* P : GS->PlayerArray) if (const AFFPlayerState* F = Cast<AFFPlayerState>(P)) N += F->Team == Team;
					return FText::Format(LOCTEXT("count", "{0} / 12 spelers"), N);
				}, 16)
			]
		];
}

TSharedRef<SWidget> SFFPrematch::WeaponCard(int32 Index)
{
	const FFWeaponDef& D = FFWeapons::All()[Index];
	const FName Id = D.Id;
	TWeakObjectPtr<AFFPlayerController> O = Owner;
	auto Bar = [](const FText& Name, float V) -> TSharedRef<SWidget>
	{
		return SNew(SVerticalBox)
			+ SVerticalBox::Slot().AutoHeight()[ Label(Name, 13, FLinearColor(0.65f, 0.65f, 0.62f)) ]
			+ SVerticalBox::Slot().AutoHeight().Padding(0, 1, 0, 5)[ SNew(SBox).HeightOverride(8)[ SNew(SProgressBar).Percent(FMath::Clamp(V, 0.05f, 1.f)).FillColorAndOpacity(FFUI::Accent) ] ];
	};
	return SNew(SBorder)
		.BorderImage(FFUI::White())
		.BorderBackgroundColor_Lambda([this, Id]() { return FSlateColor(ChosenWeapon == Id ? FLinearColor(0.25f, 0.17f, 0.06f, 0.95f) : FLinearColor(0.08f, 0.08f, 0.08f, 0.95f)); })
		.Padding(14)
		[
			SNew(SVerticalBox)
			+ SVerticalBox::Slot().AutoHeight()[ SNew(STextBlock).Text(D.Name).Font(FFUI::Font(20, true)).ColorAndOpacity(FLinearColor::White) ]
			+ SVerticalBox::Slot().AutoHeight()[ Label(D.Kind, 14, FFUI::Accent) ]
			+ SVerticalBox::Slot().AutoHeight().Padding(0, 6)[ SNew(SBox).HeightOverride(44)[ Label(D.Info, 14) ] ]
			+ SVerticalBox::Slot().AutoHeight()[ Bar(LOCTEXT("dmg", "Schade"), D.Damage / 90.f) ]
			+ SVerticalBox::Slot().AutoHeight()[ Bar(LOCTEXT("rof", "Vuursnelheid"), 0.065f / D.Interval) ]
			+ SVerticalBox::Slot().AutoHeight()[ Bar(LOCTEXT("range", "Bereik"), D.FalloffEnd / 300.f + 0.1f) ]
			+ SVerticalBox::Slot().AutoHeight()[ Bar(LOCTEXT("acc", "Precisie"), 1.f - D.SpreadHip / 8.f) ]
			+ SVerticalBox::Slot().AutoHeight()[ Bar(LOCTEXT("mag", "Magazijn"), D.Mag / 32.f) ]
			+ SVerticalBox::Slot().AutoHeight().Padding(0, 8, 0, 0)
			[
				SNew(SButton).HAlign(HAlign_Center).ContentPadding(FMargin(10, 8))
				.OnClicked_Lambda([this, O, Id]()
				{
					ChosenWeapon = Id;
					if (UFFGameInstance* G = GI(O)) { G->Profile()->LastWeapon = Id; G->SaveProfile(); }
					if (O.IsValid())
					{
						O->ServerRequestLoadout(Id);
						O->ShowScreen(EFFScreen::None);
					}
					return FReply::Handled();
				})
				[ SNew(STextBlock).Text(LOCTEXT("deploy", "Inzetten")).Font(FFUI::Font(18, true)) ]
			]
		];
}

// =================================================================== pauzemenu

void SFFPauseMenu::Construct(const FArguments& Args)
{
	Owner = Args._Owner;
	TWeakObjectPtr<AFFPlayerController> O = Owner;
	UFFGameInstance* G = GI(O);
	const bool bOverdrive = O.IsValid() && O->GetWorld() && O->GetWorld()->GetGameState<AFFOverdriveState>();
	const AFFPlayerState* PS = O.IsValid() ? O->GetPlayerState<AFFPlayerState>() : nullptr;
	const uint8 Other = PS && PS->Team != 0 ? 0 : 1;       // Overdrive: meedoen of toekijken
	const FText SwitchText = !bOverdrive ? LOCTEXT("switch", "Team of wapen wisselen") : (Other ? LOCTEXT("join", "Meedoen") : LOCTEXT("watch", "Alleen kijken"));

	// Uitleg van Overdrive naast het menu
	TSharedRef<SVerticalBox> Help = SNew(SVerticalBox);
	if (bOverdrive)
	{
		Help->AddSlot().AutoHeight().Padding(0, 0, 0, 8)[ FFUI::Title(LOCTEXT("odT", "OVERDRIVE"), 24) ];
		Help->AddSlot().AutoHeight().Padding(0, 0, 0, 10)[ SNew(SBox).WidthOverride(460.f)[ Label(LOCTEXT("odhelp", "Loop over wapens, leven en pantser om ze te pakken. Houd springen vast om vaart te houden. Schiet met de Hamer op de grond om hoger te springen.\n\nWapens: 1 t/m 6, muiswiel of Q/E, controller LB/RB. Stand: Tab of Select."), 15) ] ];
		for (int32 k = 0; k < FFOD::PowerCount; k++)
		{
			const FFODItem* I = FFOD::FindItem(FFOD::PowerId(k));
			Help->AddSlot().AutoHeight()[ Label(FText::FromString(I->Name + TEXT(": ") + I->Info), 15, I->Color * 0.7f + FLinearColor(0.3f, 0.3f, 0.3f, 0.3f)) ];
		}
	}
	ChildSlot.HAlign(HAlign_Center).VAlign(VAlign_Center)
	[
		SAssignNew(Switcher, SWidgetSwitcher)
		+ SWidgetSwitcher::Slot()
		[
			SNew(SHorizontalBox)
			+ SHorizontalBox::Slot().AutoWidth()
			[ FFUI::Panel(
				SNew(SVerticalBox)
				+ SVerticalBox::Slot().AutoHeight().Padding(0, 0, 0, 12)[ FFUI::Title(LOCTEXT("paused", "MENU"), 34) ]
				+ SVerticalBox::Slot().AutoHeight()[ FFUI::Button(LOCTEXT("resume", "Verder spelen"), FSimpleDelegate::CreateLambda([O]() { if (O.IsValid()) O->ShowScreen(EFFScreen::None); })) ]
				+ SVerticalBox::Slot().AutoHeight()[ FFUI::Button(SwitchText, FSimpleDelegate::CreateLambda([O, bOverdrive, Other]()
				{
					if (!O.IsValid()) return;
					if (bOverdrive) O->ServerRequestTeam(Other);
					O->ShowScreen(bOverdrive ? EFFScreen::None : EFFScreen::Prematch);
				})) ]
				+ SVerticalBox::Slot().AutoHeight()[ FFUI::Button(LOCTEXT("set", "Instellingen"), FSimpleDelegate::CreateLambda([this]() { ShowPage(Switcher, 1); })) ]
				+ SVerticalBox::Slot().AutoHeight()[ FFUI::Button(LOCTEXT("admin", "Admin"), FSimpleDelegate::CreateLambda([this]() { ShowPage(Switcher, 2); })) ]
				+ SVerticalBox::Slot().AutoHeight()[ FFUI::Button(LOCTEXT("tomenu", "Naar hoofdmenu"), FSimpleDelegate::CreateLambda([O]() { if (UFFGameInstance* G2 = GI(O)) G2->ReturnToMainMenu(); })) ]
				+ SVerticalBox::Slot().AutoHeight()[ FFUI::Button(LOCTEXT("quit", "Afsluiten"), FSimpleDelegate::CreateLambda([O]() { if (O.IsValid()) O->ConsoleCommand(TEXT("quit")); })) ]
			) ]
			+ SHorizontalBox::Slot().AutoWidth().Padding(bOverdrive ? 14.f : 0.f, 0, 0, 0)
			[ SNew(SBox).Visibility(bOverdrive ? EVisibility::SelfHitTestInvisible : EVisibility::Collapsed)[ FFUI::Panel(Help) ] ]
		]
		+ SWidgetSwitcher::Slot()[ SNew(SFFSettings).Owner(Owner).OnBack(FSimpleDelegate::CreateLambda([this]() { ShowPage(Switcher, 0); })) ]
		+ SWidgetSwitcher::Slot()
		[
			FFUI::Panel(
				SNew(SBox).WidthOverride(700.f)
				[
					SNew(SVerticalBox)
					+ SVerticalBox::Slot().AutoHeight().Padding(0, 0, 0, 12)[ FFUI::Title(LOCTEXT("adminT", "ADMIN"), 32) ]
					+ SVerticalBox::Slot().AutoHeight()[ Label(LOCTEXT("adminpw", "Server-wachtwoord (niet nodig als jij de host bent)")) ]
					+ SVerticalBox::Slot().AutoHeight().Padding(0, 4, 0, 10)[ SAssignNew(AdminPass, SEditableTextBox).IsPassword(true).Font(FFUI::Font(18)).Text(FText::FromString(G ? G->Profile()->AdminServerPassword : FString())) ]
					+ SVerticalBox::Slot().AutoHeight()[ Label(LOCTEXT("cmdhelp", "Opdracht, bijv.: teamname 1 Rood  |  kick Piet  |  move Piet 2  |  restart  |  scorelimit 30")) ]
					+ SVerticalBox::Slot().AutoHeight().Padding(0, 4, 0, 10)[ SAssignNew(AdminCmd, SEditableTextBox).Font(FFUI::Font(18)) ]
					+ SVerticalBox::Slot().AutoHeight()[ FFUI::Button(LOCTEXT("send", "Uitvoeren"), FSimpleDelegate::CreateLambda([this, O]()
					{
						if (O.IsValid()) O->ServerAdmin(AdminPass->GetText().ToString(), AdminCmd->GetText().ToString());
					})) ]
					+ SVerticalBox::Slot().AutoHeight().Padding(0, 6)[ LabelDyn([O]() { double T; return O.IsValid() ? FText::FromString(O->GetLastMessage(T)) : FText(); }, 16, FFUI::Accent) ]
					+ SVerticalBox::Slot().AutoHeight()[ FFUI::Button(LOCTEXT("back", "Terug"), FSimpleDelegate::CreateLambda([this]() { ShowPage(Switcher, 0); })) ]
				]
			)
		]
	];
}

#undef LOCTEXT_NAMESPACE

// ------------------------------------------------------------------ focus

static TSharedPtr<SWidget> FindFirstButton(const TSharedRef<SWidget>& Root)
{
	// Bij een paginawisselaar telt alleen de zichtbare pagina.
	if (Root->GetType() == TEXT("SWidgetSwitcher"))
	{
		const TSharedPtr<SWidget> Active = StaticCastSharedRef<SWidgetSwitcher>(Root)->GetActiveWidget();
		return Active.IsValid() ? FindFirstButton(Active.ToSharedRef()) : nullptr;
	}
	FChildren* Children = Root->GetChildren();
	for (int32 i = 0; Children && i < Children->Num(); ++i)
	{
		const TSharedRef<SWidget> Child = Children->GetChildAt(i);
		if (!Child->GetVisibility().IsVisible() || !Child->IsEnabled()) continue;
		if (Child->GetType() == TEXT("SButton") && Child->SupportsKeyboardFocus()) return Child;
		if (TSharedPtr<SWidget> Found = FindFirstButton(Child)) return Found;
	}
	return nullptr;
}

FReply SFFScreen::OnFocusReceived(const FGeometry& MyGeometry, const FFocusEvent& InFocusEvent)
{
	if (TSharedPtr<SWidget> First = FindFirstButton(AsShared()))
	{
		return FReply::Handled().SetUserFocus(First.ToSharedRef(), EFocusCause::SetDirectly);
	}
	return FReply::Handled();
}

void SFFScreen::ShowPage(const TSharedPtr<SWidgetSwitcher>& Pages, int32 Index)
{
	if (!Pages.IsValid()) return;
	Pages->SetActiveWidgetIndex(Index);
	// De knop met focus is nu verborgen: focus naar de eerste knop van de nieuwe pagina.
	FSlateApplication::Get().SetAllUserFocus(AsShared(), EFocusCause::SetDirectly);
}
