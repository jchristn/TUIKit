namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using Test.Shared.Suites;
    using Touchstone.Core;
    using TUIKit;

    /// <summary>
    /// Central registry of all TUIKit Touchstone test suites. Every runner (Automated, xUnit,
    /// NUnit) consumes <see cref="All"/> so the same descriptors execute everywhere.
    /// </summary>
    public static class TUIKitSuites
    {
        /// <summary>
        /// Gets every test suite descriptor defined for TUIKit. Never null. Suites are added here
        /// as each feature phase lands in <c>TUIKIT_PLAN.md</c>.
        /// </summary>
        public static IReadOnlyList<TestSuiteDescriptor> All
        {
            get
            {
                return new List<TestSuiteDescriptor>
                {
                    LibrarySuite(),
                    GeometrySuite.Suite(),
                    ColorStyleSuite.Suite(),
                    UnicodeSuite.Suite(),
                    BufferSurfaceSuite.Suite(),
                    StyledTextSuite.Suite(),
                    TerminalSuite.Suite(),
                    HyperlinkSuite.Suite(),
                    RenderSuite.Suite(),
                    LayoutSuite.Suite(),
                    RegionBackgroundSuite.Suite(),
                    ContentSuite.Suite(),
                    MarkdownSuite.Suite(),
                    MarkdownParsingSuite.Suite(),
                    MarkdownInlineSuite.Suite(),
                    MarkdownOptionsSuite.Suite(),
                    MarkdownLayoutSuite.Suite(),
                    MarkdownTableSuite.Suite(),
                    MarkdownApiSuite.Suite(),
                    MarkdownPaneSuite.Suite(),
                    MarkdownViewSuite.Suite(),
                    MarkdownStreamingSuite.Suite(),
                    MarkdownInvariantSuite.Suite(),
                    MarkdownViewKeysSuite.Suite(),
                    MarkdownThemeSuite.Suite(),
                    MarkdownStreamingPrefixSuite.Suite(),
                    MarkdownSearchSuite.Suite(),
                    MarkdownTailFollowSuite.Suite(),
                    MarkdownLayoutCacheSuite.Suite(),
                    InputSuite.Suite(),
                    MouseLinkSuite.Suite(),
                    SelectionSuite.Suite(),
                    MouseSelectionSuite.Suite(),
                    ModalSuite.Suite(),
                    DialogModalSuite.Suite(),
                    MultiSelectSuite.Suite(),
                    WidgetSuite.Suite(),
                    PromptTimelineSuite.Suite(),
                    WidgetStyleSuite.Suite(),
                    HostingSuite.Suite(),
                    DiagnosticsSuite.Suite(),
                    TelemetrySuite.Suite(),
                    CoverageSuite.Suite(),
                    MarkupThemeSuite.Suite(),
                    HostErgonomicsSuite.Suite(),
                    LayoutDslSuite.Suite(),
                    NewWidgetsSuite.Suite(),
                    FocusFormsPromptsSuite.Suite(),
                    RichContentSuite.Suite(),
                    ChartsIconsColorSuite.Suite(),
                    ReactiveAnimationSuite.Suite(),
                    SplitMenuFileSuite.Suite(),
                    VisualEffectsSuite.Suite(),
                    AsciiArtSuite.Suite(),
                    ModalLinkLifecycleSuite.Suite(),
                    KeyBindingSuite.Suite(),
                    ValueValidationSuite.Suite(),
                    LayoutConstraintSuite.Suite(),
                    InputWidgetSuite.Suite(),
                    ImageProtocolSuite.Suite(),
                    HostValidationSuite.Suite(),
                    CoreValidationSuite.Suite(),
                    LayoutThemeValidationSuite.Suite(),
                    InputRoutingValidationSuite.Suite(),
                    BackendModalValidationSuite.Suite(),
                    ContentValidationSuite.Suite(),
                    DiagnosticsValidationSuite.Suite(),
                    WidgetGuardValidationSuite.Suite(),
                    StyledOutputSuite.Suite(),
                    UsabilitySuite.Suite(),
                    UtilitiesSuite.Suite(),
                    PanelsSuite.Suite(),
                    StreamingTranscriptSuite.Suite(),
                    GenericListSuite.Suite(),
                    ListEditingSuite.Suite(),
                    ListEditorModalSuite.Suite(),
                    CheckTreeSuite.Suite(),
                    FileSelectModalSuite.Suite(),
                    CommandRegistrySuite.Suite(),
                    AutocompleteSuite.Suite(),
                    ScrollFormSuite.Suite(),
                    NavigationKeysSuite.Suite(),
                    MouseProtocolSuite.Suite(),
                    MouseProtocolNegativeSuite.Suite(),
                    MouseHoverRoutingSuite.Suite(),
                    MouseClickSynthesisSuite.Suite(),
                    MouseWidgetSuite.Suite(),
                    ModalMouseRoutingSuite.Suite(),
                    WidgetMouseCoverageSuite.Suite(),
                    DistributionChartsSuite.Suite(),
                    FullscreenSuite.Suite(),
                    FocusScopeSuite.Suite(),
                    ChangeEventsSuite.Suite(),
                    DataTableUpgradeSuite.Suite(),
                    FormControlsSuite.Suite(),
                    ThemeNotificationsSuite.Suite(),
                    UpstreamRenderingSuite.Suite(),
                    HeadlessMouseSuite.Suite(),
                    NotificationCoalescingSuite.Suite(),
                    FocusFrameSuite.Suite(),
                    TabFocusSuite.Suite(),
                    KeyHintsSuite.Suite(),
                    TailFollowSuite.Suite(),
                    ClickRegionSuite.Suite(),
                    FocusAuditSuite.Suite(),
                    FocusFollowUpSuite.Suite(),
                    FrameGeometrySuite.Suite(),
                    GutterFallbackSuite.Suite(),
                    WholeFocusedFrameSuite.Suite(),
                    DialogFocusStyleSuite.Suite(),
                    FocusRepairSuite.Suite(),
                    HeadlessHostSuite.Suite(),
                    TailFollowShrinkSuite.Suite(),
                    ToastKeySuite.Suite(),
                    FramedStackSuite.Suite(),
                    TabStripSuite.Suite(),
                    TypingHintsSuite.Suite(),
                    TextFieldEditingSuite.Suite(),
                    TextFieldPrefillSuite.Suite(),
                    TextFieldValidationSuite.Suite(),
                    PasteRoutingSuite.Suite(),
                    FuzzyListPickerSuite.Suite(),
                    FuzzyListMultiSelectSuite.Suite(),
                    DataTablePagingSuite.Suite(),
                    DataTableLoadStateSuite.Suite(),
                    DataTableLoaderSuite.Suite(),
                    DataTableColumnsSuite.Suite(),
                    FormLayoutSuite.Suite(),
                    FormValidationSuite.Suite(),
                    FormSubmitSuite.Suite(),
                    FormDirtySuite.Suite(),
                    WizardSuite.Suite(),
                    WizardModalSuite.Suite(),
                    DiffViewUnifiedSuite.Suite(),
                    DiffViewSearchSuite.Suite(),
                    HeatMapInteractionSuite.Suite(),
                    CalendarHeatMapSuite.Suite(),
                    HeatMapSpacingSuite.Suite(),
                    TerminalTitleSuite.Suite(),
                    HardeningSuite.Suite(),
                    HeatMapPaletteSuite.Suite()
                };
            }
        }

        /// <summary>
        /// Builds the suite covering library-level metadata. Serves as the end-to-end smoke test
        /// that the Touchstone pipeline is wired correctly across all runners.
        /// </summary>
        /// <returns>The library metadata suite descriptor.</returns>
        public static TestSuiteDescriptor LibrarySuite()
        {
            return new TestSuiteDescriptor(
                suiteId: "Library",
                displayName: "Library Metadata",
                cases: new List<TestCaseDescriptor>
                {
                    new TestCaseDescriptor(
                        suiteId: "Library",
                        caseId: "NameIsTUIKit",
                        displayName: "Library name is TUIKit",
                        executeAsync: _ =>
                        {
                            if (TuiKitLibrary.Name != "TUIKit")
                                throw new InvalidOperationException(
                                    "Expected library name 'TUIKit' but got '" + TuiKitLibrary.Name + "'.");

                            return System.Threading.Tasks.Task.CompletedTask;
                        }),

                    new TestCaseDescriptor(
                        suiteId: "Library",
                        caseId: "VersionNotEmpty",
                        displayName: "Library reports a non-empty version",
                        executeAsync: _ =>
                        {
                            if (string.IsNullOrEmpty(TuiKitLibrary.Version))
                                throw new InvalidOperationException("Library version was null or empty.");

                            return System.Threading.Tasks.Task.CompletedTask;
                        })
                });
        }
    }
}
