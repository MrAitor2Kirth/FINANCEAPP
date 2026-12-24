namespace FINANCEAPP
{
    public partial class MainPage : ContentPage
    {
        public MainPage()
        {
            InitializeComponent();
#if ANDROID
            // .NET 10 dibuja de borde a borde en Android: sin esto la barra de estado se monta sobre la app (SPEC-27-01)
            SafeAreaEdges = new SafeAreaEdges(SafeAreaRegions.Container);
#endif
        }
    }
}
