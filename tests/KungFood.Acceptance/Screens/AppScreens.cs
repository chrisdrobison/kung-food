using KungFood.Acceptance.Support;

namespace KungFood.Acceptance.Screens;

public sealed class AppScreens(Device device)
{
    public SignInScreen SignIn { get; } = new(device);

    public RegisterScreen Register { get; } = new(device);

    public ForgotPasswordScreen ForgotPassword { get; } = new(device);

    public ResetPasswordScreen ResetPassword { get; } = new(device);

    public WelcomeScreen Welcome { get; } = new(device);

    public HomeScreen Home { get; } = new(device);

    public TonightScreen Tonight { get; } = new(device);

    public RecipesScreen Recipes { get; } = new(device);

    public CookModeScreen CookMode { get; } = new(device);

    public WeightViewScreen WeightView { get; } = new(device);

    public SideBarScreen SideBar { get; } = new(device);

    public FilterSheet Filter { get; } = new(device);

    public SearchScreen Search { get; } = new(device);

    public TagsScreen Tags { get; } = new(device);

    public CookbooksScreen Cookbooks { get; } = new(device);

    public CookbookSharingScreen CookbookSharing { get; } = new(device);

    public RecipeCommentsScreen RecipeComments { get; } = new(device);

    public CookbookActivityScreen CookbookActivity { get; } = new(device);

    public CookLogScreen CookLog { get; } = new(device);

    public ShoppingScreen Shopping { get; } = new(device);

    public PantryScreen Pantry { get; } = new(device);

    public PlanScreen Plan { get; } = new(device);

    public CalendarFeedScreen CalendarFeed { get; } = new(device);
    public ConnectClaudeJourney ConnectClaude { get; } = new(device);

    public RecipeEditorScreen Editor { get; } = new(device);

    public RecipeHistoryScreen History { get; } = new(device);

    public RecipePhotoScreen Photo { get; } = new(device);

    public ImportScreen Import { get; } = new(device);

    public ImportBookmarkScreen ImportBookmark { get; } = new(device);

    public AccountMenu Account { get; } = new(device);

    public HouseholdScreen Household { get; } = new(device);

    public InvitationsScreen Invitations { get; } = new(device);

    public PeopleScreen People { get; } = new(device);

    public EaterFoodsScreen EaterFoods { get; } = new(device);

    public YourAccountScreen YourAccount { get; } = new(device);

    public GoogleScreen Google { get; } = new(device);

    public ExportScreen Export { get; } = new(device);

    public ControlSizeChecks ControlSizes { get; } = new(device);
}
