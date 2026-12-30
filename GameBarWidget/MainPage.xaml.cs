using Microsoft.Gaming.XboxGameBar;
using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Threading.Tasks;
using Windows.Data.Json;
using Windows.Gaming.Input;
using Windows.Media;
using Windows.System;
using Windows.UI;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using Windows.UI.ViewManagement.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Navigation;

namespace YouTubeMusic.GameBarWidget
{
    public sealed class TrackItem
    {
        public int Index { get; set; }
        public string Title { get; set; }
        public string Artist { get; set; }
        public ImageSource Cover { get; set; }
        public bool IsContainer { get; set; }
        public string BadgeText { get; set; }
        public Visibility BadgeVisibility => IsContainer ? Visibility.Visible : Visibility.Collapsed;
        public string ActionGlyph => IsContainer ? "\uE76C" : "\uE768";
    }

    public sealed partial class MainPage : Page
    {
        private const string HomeUrl = "https://music.youtube.com/";
        private const string SignInUrl =
            "https://accounts.google.com/ServiceLogin?ltmpl=music&service=youtube&uilel=3&passive=true&continue=https%3A%2F%2Fmusic.youtube.com%2Fsignin%3Faction_handle_signin%3Dtrue%26next%3Dhttps%253A%252F%252Fmusic.youtube.com%252F&hl=es";
        private const double CompactWidth = 460;
        private const double CompactHeight = 112;
        private const double FullWidth = 680;
        private const double FullHeight = 560;

        // Script del motor oculto:
        // 1) Bloquea onbeforeunload (evita el diálogo "¿Abandonar sitio?")
        // 2) Extracción de la vista ACTIVA, portadas HTTPS desde Polymer data,
        //    categorías funcionales, cola de reproducción y navegación SPA sin cortar la música.
        private const string EngineScript = @"(()=>{
if(window.__ytmV2Ready)return;window.__ytmV2Ready=true;

// 1) Anula beforeunload por completo para que nunca salga el diálogo '¿Abandonar sitio?'
try{
 Object.defineProperty(window,'onbeforeunload',{configurable:true,get(){return null;},set(){}});
 window.addEventListener('beforeunload',e=>{e.stopImmediatePropagation();},true);
}catch(e){}

window.__ytmUserMuted=false;

// Helper: obtiene únicamente el contenedor de página actualmente VISIBLE (ignora páginas SPA anteriores ocultas en el DOM)
const getActiveRoot=()=>{
 const isDetail=location.pathname.includes('/playlist')||location.pathname.includes('/browse/VL')||location.pathname.includes('/browse/MPRE')||location.pathname.includes('/browse/RDCLAK')||location.pathname.includes('/browse/OLAK')||location.pathname.includes('/browse/UC');
 const candidates=[...document.querySelectorAll('ytmusic-search-page, ytmusic-browse-response')].filter(el=>{
  if(el.hasAttribute('hidden'))return false;
  const s=getComputedStyle(el);
  if(s.display==='none'||s.visibility==='hidden')return false;
  return true;
 });
 if(isDetail){
  const rev=[...candidates].reverse();
  const detailRoot=rev.find(el=>el.querySelector('ytmusic-playlist-shelf-renderer, ytmusic-detail-header-renderer, ytmusic-responsive-header-renderer, ytmusic-two-column-browse-results-renderer, ytmusic-immersive-header-renderer'));
  if(detailRoot)return detailRoot;
 }
 return candidates.length?candidates[candidates.length-1]:(document.querySelector('#contents')||document);
};

// Helper: extrae la URL HTTPS real de portada desde los datos internos de Polymer (evita el gif lazy-load 1x1)
const findThumbUrl=(obj,depth=0)=>{
 if(!obj||typeof obj!=='object'||depth>6)return '';
 if(Array.isArray(obj.thumbnails)&&obj.thumbnails.length){
  const last=obj.thumbnails[obj.thumbnails.length-1];
  if(last&&typeof last.url==='string'&&last.url.startsWith('http'))return last.url;
 }
 for(const k of ['thumbnail','thumbnailRenderer','musicThumbnailRenderer','croppedSquareThumbnailRenderer']){
  if(obj[k]){
   const found=findThumbUrl(obj[k],depth+1);
   if(found)return found;
  }
 }
 return '';
};

const getThumb=el=>{
 const data=el.data||(el.__data&&el.__data.data)||null;
 const fromData=findThumbUrl(data);
 if(fromData)return fromData;
 const img=el.querySelector('img#img,img');
 const src=img?(img.currentSrc||img.src||''):'';
 return src.startsWith('http')?src:'';
};

// Navegación SPA sin recargar la página (mantiene la música sonando y evita beforeunload)
window.__ytmNavBrowseId=browseId=>{
 try{
  const app=document.querySelector('ytmusic-app');
  if(app&&typeof app.fire==='function'){
   app.fire('yt-navigate',{endpoint:{browseEndpoint:{browseId}}});
   return 'spa';
  }
 }catch(e){}
 return 'fallback';
};

window.__ytmNavSpa=target=>{
 try{
  const app=document.querySelector('ytmusic-app');
  if(target==='home'||target==='explore'||target==='library'){
   const browseId=target==='home'?'FEmusic_home':target==='explore'?'FEmusic_explore':'FEmusic_liked_playlists';
   if(app&&typeof app.fire==='function'){
    app.fire('yt-navigate',{endpoint:{browseEndpoint:{browseId}}});
    return 'spa';
   }
   const navEntries=[...document.querySelectorAll('ytmusic-guide-entry-renderer, ytmusic-pivot-bar-item-renderer')];
   const match=navEntries.find(e=>{
    const d=e.data||(e.__data&&e.__data.data);
    const id=d?.navigationEndpoint?.browseEndpoint?.browseId||'';
    if(target==='home')return id==='FEmusic_home';
    if(target==='explore')return id==='FEmusic_explore';
    return id.includes('library')||id.includes('liked');
   });
   if(match){(match.querySelector('tp-yt-paper-item,a')||match).click();return 'click';}
  }
 }catch(e){}
 return 'fallback';
};

window.__ytmSearchSpa=q=>{
 try{
  const app=document.querySelector('ytmusic-app');
  if(app&&typeof app.fire==='function'){
   app.fire('yt-navigate',{endpoint:{searchEndpoint:{query:q}}});
   return 'spa';
  }
 }catch(e){}
 return 'fallback';
};

window.__ytmChips=[];
window.__ytmExtractChips=()=>{
 const chips=[...document.querySelectorAll('ytmusic-chip-cloud-chip-renderer')].filter(c=>!c.closest('[hidden]')&&getComputedStyle(c).display!=='none');
 const out=[];const seen=new Set();window.__ytmChips=[];
 for(const c of chips){
  const label=(c.innerText||c.textContent||'').trim();
  if(!label||label.length>30||seen.has(label))continue;
  seen.add(label);
  const selected=c.hasAttribute('is-selected')||c.getAttribute('aria-selected')==='true';
  const idx=window.__ytmChips.length;
  window.__ytmChips.push(c);
  out.push({idx,label,selected});
  if(out.length>=14)break;
 }
 return JSON.stringify(out);
};

window.__ytmClickChip=idx=>{
 const c=window.__ytmChips[idx];
 if(!c)return false;
 const data=c.data||(c.__data&&c.__data.data);
 const ep=data&&data.navigationEndpoint;
 const app=document.querySelector('ytmusic-app');
 if(ep&&app&&typeof app.fire==='function'){
  app.fire('yt-navigate',{endpoint:ep});
  return true;
 }
 const a=c.querySelector('a.yt-simple-endpoint,a,button')||c;
 a.click();
 return true;
};

const extractBrowseInfo=(el,data)=>{
 const links=[...el.querySelectorAll('a.yt-simple-endpoint[href]')];
 const browseLink=links.find(a=>{const h=a.getAttribute('href')||'';return h.includes('browse/')||h.includes('playlist?list=');})||null;
 const href=browseLink?(browseLink.getAttribute('href')||''):(links[0]?(links[0].getAttribute('href')||''):'');
 const candidates=[
  data&&data.navigationEndpoint,
  data&&data.title&&data.title.runs&&data.title.runs[0]&&data.title.runs[0].navigationEndpoint,
  data&&data.flexColumns&&data.flexColumns[0]&&data.flexColumns[0].musicResponsiveListItemFlexColumnRenderer&&data.flexColumns[0].musicResponsiveListItemFlexColumnRenderer.text&&data.flexColumns[0].musicResponsiveListItemFlexColumnRenderer.text.runs&&data.flexColumns[0].musicResponsiveListItemFlexColumnRenderer.text.runs[0]&&data.flexColumns[0].musicResponsiveListItemFlexColumnRenderer.text.runs[0].navigationEndpoint,
 ];
 let browseEp=null;
 let plId='';
 for(const ep of candidates){
  if(!ep)continue;
  if(ep.browseEndpoint){browseEp=ep;break;}
  if(!plId&&ep.watchPlaylistEndpoint&&ep.watchPlaylistEndpoint.playlistId)plId=ep.watchPlaylistEndpoint.playlistId;
 }
 if(!plId&&href.includes('list=')){
  try{plId=new URL(href,location.origin).searchParams.get('list')||'';}catch(e){}
 }
 return {browseEp,browseLink,href,plId};
};

window.__ytmItems=[];
window.__ytmExtract=()=>{
 const root=getActiveRoot();
 if(!root)return JSON.stringify({items:[],isPlaylistPage:true,headerTitle:''});
 const isPlaylistPage=location.pathname.includes('/playlist')||location.pathname.includes('/browse/VL')||location.pathname.includes('/browse/MPRE')||location.pathname.includes('/browse/RDCLAK')||location.pathname.includes('/browse/OLAK')||!!root.querySelector('ytmusic-playlist-shelf-renderer,ytmusic-detail-header-renderer,ytmusic-responsive-header-renderer');
 const selector=isPlaylistPage
  ?'ytmusic-responsive-list-item-renderer'
  :'ytmusic-responsive-list-item-renderer, ytmusic-two-row-item-renderer';
 const nodes=[...root.querySelectorAll(selector)].filter(el=>!el.closest('[hidden]')&&getComputedStyle(el).display!=='none');
 const out=[];const seen=new Set();window.__ytmItems=[];
 for(const el of nodes){
  const titleEl=el.querySelector('.title,.title-column yt-formatted-string,yt-formatted-string.title,a.yt-simple-endpoint');
  const title=(titleEl&&(titleEl.innerText||titleEl.textContent)||'').trim();
  if(!title||seen.has(title))continue;
  seen.add(title);
  const data=el.data||(el.__data&&el.__data.data)||null;
  const isContainer=false;
  const shelf=el.closest('ytmusic-carousel-shelf-renderer,ytmusic-shelf-renderer');
  const shelfTitle=shelf?(shelf.querySelector('h2 .title,h2 yt-formatted-string,.header .title')?.innerText||'').trim():'';
  const subEl=el.querySelector('.subtitle,.secondary-flex-columns yt-formatted-string,.byline');
  const rawArtist=(subEl&&(subEl.innerText||subEl.textContent)||'YouTube Music').replace(/\s+/g,' ').trim();
  const badge='';
  const artist=shelfTitle&&!rawArtist.includes(shelfTitle)?`${shelfTitle} • ${rawArtist}`:rawArtist;
  const thumb=getThumb(el);
  const idx=window.__ytmItems.length;
  window.__ytmItems.push({el,isContainer:false});
  out.push({idx,title,artist,thumb,isContainer:false,badge});
  if(out.length>=60)break;
 }
 const headerTitle=(root.querySelector('ytmusic-detail-header-renderer h2, ytmusic-responsive-header-renderer h1, ytmusic-immersive-header-renderer .title')?.innerText||'').trim();
 return JSON.stringify({items:out,isPlaylistPage,headerTitle});
};

window.__ytmPlay=idx=>{
 const entry=window.__ytmItems[idx];
 if(!entry||!entry.el)return 'none';
 const app=document.querySelector('ytmusic-app');
 if(entry.isContainer){
  if(entry.browseLink){
   entry.browseLink.click();
   return 'nav';
  }
  if(entry.browseEp&&app&&typeof app.fire==='function'){
   app.fire('yt-navigate',{endpoint:entry.browseEp});
   return 'nav';
  }
  if(entry.plId&&app&&typeof app.fire==='function'){
   app.fire('yt-navigate',{endpoint:{browseEndpoint:{browseId:'VL'+entry.plId}}});
   return 'nav';
  }
  return 'nav';
 }
 const play=entry.el.querySelector('ytmusic-play-button-renderer #play-button, ytmusic-play-button-renderer, .play-button');
 if(play){play.click();return 'play';}
 const fallback=entry.el.querySelector('a.yt-simple-endpoint');
 if(fallback){fallback.click();return 'nav';}
 entry.el.click();return 'click';
};

window.__ytmPlayAll=()=>{
 const root=getActiveRoot();
 const btn=root.querySelector('ytmusic-detail-header-renderer yt-button-renderer button, ytmusic-responsive-header-renderer ytmusic-play-button-renderer, ytmusic-responsive-header-renderer button[aria-label*=""Reproducir""], ytmusic-responsive-header-renderer button[aria-label*=""Play""]');
 if(btn){btn.click();return true;}
 if(window.__ytmItems.length>0){window.__ytmPlay(0);return true;}
 return false;
};

window.__ytmQueueItems=[];
window.__ytmExtractQueue=()=>{
 const nodes=[...document.querySelectorAll('ytmusic-player-queue-item')];
 const out=[];window.__ytmQueueItems=[];
 for(const el of nodes){
  const titleEl=el.querySelector('.song-title,yt-formatted-string.song-title');
  const title=(titleEl&&(titleEl.innerText||titleEl.textContent)||'').trim();
  if(!title)continue;
  const subEl=el.querySelector('.byline,yt-formatted-string.byline');
  const artist=(subEl&&(subEl.innerText||subEl.textContent)||'En cola').replace(/\s+/g,' ').trim();
  const thumb=getThumb(el);
  const idx=window.__ytmQueueItems.length;
  window.__ytmQueueItems.push(el);
  out.push({idx,title,artist,thumb});
  if(out.length>=50)break;
 }
 return JSON.stringify(out);
};

window.__ytmPlayQueue=idx=>{
 const el=window.__ytmQueueItems[idx];
 if(!el)return false;
 const play=el.querySelector('ytmusic-play-button-renderer,.play-button');
 if(play){play.click();return true;}
 el.click();return true;
};

window.__ytmPlayRandomSurprise=()=>{
 const q=[...document.querySelectorAll('ytmusic-player-queue-item')];
 if(q.length>2){
  const curIdx=q.findIndex(el=>el.hasAttribute('selected'));
  let candidates=q.filter((_,i)=>i!==curIdx&&i!==curIdx+1);
  if(!candidates.length)candidates=q.filter((_,i)=>i!==curIdx);
  const pick=candidates[Math.floor(Math.random()*candidates.length)];
  const play=pick.querySelector('ytmusic-play-button-renderer #play-button, ytmusic-play-button-renderer, .play-button')||pick;
  play.click();
  return 'queue';
 }
 if(window.__ytmItems&&window.__ytmItems.length>1){
  const pick=window.__ytmItems[Math.floor(Math.random()*window.__ytmItems.length)];
  const play=pick.el.querySelector('ytmusic-play-button-renderer #play-button, ytmusic-play-button-renderer, .play-button')||pick.el;
  play.click();
  return 'list';
 }
 return 'none';
};

window.__ytmSafeBack=()=>{
 if(location.pathname==='/'||location.pathname==='')return 'home';
 window.history.back();
 return 'back';
};
})();";

        private static readonly BitmapImage DefaultCover =
            new BitmapImage(new Uri("ms-appx:///Assets/Square44x44Logo.png"));

        private XboxGameBarWidget _widget;
        private SystemMediaTransportControls _mediaControls;
        private DispatcherTimer _syncTimer;
        private DispatcherTimer _gamepadTimer;
        private DispatcherTimer _seekTimer;
        private readonly ObservableCollection<TrackItem> _tracks = new ObservableCollection<TrackItem>();
        private readonly ObservableCollection<TrackItem> _queue = new ObservableCollection<TrackItem>();
        private bool _initializing;
        private bool _isCompactMode;
        private bool _updatingControls;
        private bool _isSignedIn;
        private bool _isMuted;
        private bool _isShuffleOn;
        private DateTime _lastAutoShuffleAt;
        private DateTime _lastSearchAt;
        private DateTime _lastBackAt;
        private DispatcherTimer _shuffleTapTimer;
        private int _shuffleTapCount;
        private double _volume = 75;
        private double _volumeBeforeMute = 75;
        private double _pendingSeek;
        private string _lastArtwork;
        private string _lastFirstTitle = "";
        private GamepadButtons _prevButtons;
        private DateTime _triggerAt;
        private DateTime _trackSkipAt;

        public MainPage()
        {
            InitializeComponent();
            IniciarSelect();
            TracksList.ItemsSource = _tracks;
            QueueList.ItemsSource = _queue;
            AttachGamepadKeyboard(SearchBox, SectionTitle);
            AttachGamepadKeyboard(EmailBox, LoginStatusText);
            AttachGamepadKeyboard(PasswordBox, LoginStatusText);
            SearchBox.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == VirtualKey.Enter)
                {
                    e.Handled = true;
                    RunSearch();
                }
            };
            SearchBox.PreviewKeyUp += (s, e) =>
            {
                if (e.Key == VirtualKey.Enter) e.Handled = true;
            };
            // Navegación directa del panel Cuenta, barra superior y Modo Compacto
            CancelLoginBtn.XYFocusDown = AccountGoLibraryBtn;
            AccountGoLibraryBtn.XYFocusRight = SignOutBtn;
            AccountGoLibraryBtn.XYFocusUp = CancelLoginBtn;
            SignOutBtn.XYFocusLeft = AccountGoLibraryBtn;
            SignOutBtn.XYFocusUp = CancelLoginBtn;
            CompactPlayPauseBtn.XYFocusUp = ModeToggleButton;
            CompactShuffleBtn.XYFocusUp = ModeToggleButton;
            FullPlayPauseBtn.XYFocusDown = HomeTab;
            ShuffleBtn.XYFocusDown = HomeTab;
            QueueBtn.XYFocusDown = AccountTab;
            HomeTab.XYFocusUp = FullPlayPauseBtn;
            ExploreTab.XYFocusUp = FullPlayPauseBtn;
            LibraryTab.XYFocusUp = FullPlayPauseBtn;
            AccountTab.XYFocusUp = QueueBtn;
            SearchBox.XYFocusUp = HomeTab;
            _shuffleTapTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(320) };
            _shuffleTapTimer.Tick += ShuffleTapTimer_Tick;
            AddHandler(UIElement.KeyUpEvent, new KeyEventHandler((s, e) =>
            {
                if (e.OriginalKey == VirtualKey.GamepadB && (_isCompactMode || QueueDrawer.Visibility == Visibility.Visible || LoginDrawer.Visibility == Visibility.Visible))
                {
                    if (HandleBackAction()) e.Handled = true;
                }
            }), true);
            Loaded += MainPage_Loaded;
            Unloaded += (s, e) => _gamepadTimer?.Stop();
            try
            {
                SystemNavigationManager.GetForCurrentView().BackRequested += MainPage_BackRequested;
            }
            catch
            {
            }
        }

        private bool _togglingCompact;
        private DateTime _lastCompactToggleAt;

        private void SafeToggleCompactMode()
        {
            if (_togglingCompact || (DateTime.UtcNow - _lastCompactToggleAt).TotalMilliseconds < 350) return;
            _togglingCompact = true;
            _lastCompactToggleAt = DateTime.UtcNow;
            try { ToggleMode(); }
            finally { _togglingCompact = false; }
        }

        private static void AttachGamepadKeyboard(Control input, TextBlock estado = null)
        {
            input.PreviewKeyDown += (s, e) =>
            {
                if (e.OriginalKey == VirtualKey.GamepadA) e.Handled = true;
            };

            input.PreviewKeyUp += async (s, e) =>
            {
                if (e.OriginalKey != VirtualKey.GamepadA) return;
                e.Handled = true;
                input.Focus(FocusState.Programmatic);

                await input.Dispatcher.RunAsync(CoreDispatcherPriority.Low, () =>
                {
                    try
                    {
                        var vista = CoreInputView.GetForCurrentView();
                        _ = vista.TryShow(CoreInputViewKind.Keyboard) || vista.TryShow();
                    }
                    catch
                    {
                    }
                });
            };
        }

        private void MainPage_BackRequested(object sender, BackRequestedEventArgs e)
        {
            if (HandleBackAction())
            {
                e.Handled = true;
            }
        }

        private void LayoutRoot_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.OriginalKey == VirtualKey.GamepadView)
            {
                e.Handled = true;
                return;
            }

            if (e.Key == VirtualKey.GamepadB || e.Key == VirtualKey.Escape)
            {
                if (HandleBackAction())
                {
                    e.Handled = true;
                }
            }
        }

        private bool HandleBackAction()
        {
            if ((DateTime.UtcNow - _lastBackAt).TotalMilliseconds < 350) return true;
            _lastBackAt = DateTime.UtcNow;

            if (LoginDrawer.Visibility == Visibility.Visible)
            {
                CloseLoginDrawer();
                return true;
            }

            if (QueueDrawer.Visibility == Visibility.Visible)
            {
                CloseQueueDrawer();
                return true;
            }

            if (_isCompactMode)
            {
                SafeToggleCompactMode();
                return true;
            }

            if (MusicEngine.CoreWebView2 != null)
            {
                _ = SafeBackSpaAsync();
                return true;
            }

            return false;
        }

        private async Task SafeBackSpaAsync()
        {
            var res = await RunScriptAsync("window.__ytmSafeBack?window.__ytmSafeBack():'home'");
            if (res != null && res.Contains("back"))
            {
                SectionTitle.Text = "Volviendo…";
                LoadingRing.IsActive = true;
                await RefreshTrackListAsync(waitForChange: true);
                await ExtractChipsFromEngineAsync();
            }
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            _widget = e.Parameter as XboxGameBarWidget;
            base.OnNavigatedTo(e);
        }

        private async void MainPage_Loaded(object sender, RoutedEventArgs e)
        {
            if (_initializing || MusicEngine.CoreWebView2 != null)
            {
                _gamepadTimer?.Start();
                return;
            }

            _initializing = true;
            try
            {
                await MusicEngine.EnsureCoreWebView2Async();
                var core = MusicEngine.CoreWebView2;
                // Desactiva los diálogos nativos de script (incluyendo "¿Abandonar sitio?" de beforeunload)
                core.Settings.AreDefaultScriptDialogsEnabled = false;
                core.Settings.IsStatusBarEnabled = false;

                await ConfigureEdgeDesktopIdentityAsync(core);
                await core.AddScriptToExecuteOnDocumentCreatedAsync(EngineScript);
                core.NavigationCompleted += Core_NavigationCompleted;
                core.NewWindowRequested += (s, a) =>
                {
                    if (!string.IsNullOrEmpty(a.Uri) && a.Uri.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                    {
                        a.Handled = true;
                        s.Navigate(a.Uri);
                    }
                };

                ConfigureMediaAndTimers();
                core.Navigate(HomeUrl);
            }
            catch (Exception ex)
            {
                SectionTitle.Text = "Error al iniciar motor: " + ex.Message;
                LoadingRing.IsActive = false;
            }
            finally
            {
                _initializing = false;
            }
        }

        private static async Task ConfigureEdgeDesktopIdentityAsync(Microsoft.Web.WebView2.Core.CoreWebView2 core)
        {
            try
            {
                var fullVersion = core.Environment?.BrowserVersionString ?? "135.0.3179.73";
                var dot = fullVersion.IndexOf('.');
                var major = dot > 0 ? fullVersion.Substring(0, dot) : "135";
                var ua = $"Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/{major}.0.0.0 Safari/537.36 Edg/{fullVersion}";
                core.Settings.UserAgent = ua;
                var payload = new JsonObject
                {
                    ["userAgent"] = JsonValue.CreateStringValue(ua),
                    ["platform"] = JsonValue.CreateStringValue("Windows"),
                }.Stringify();
                await core.CallDevToolsProtocolMethodAsync("Emulation.setUserAgentOverride", payload);
            }
            catch
            {
            }
        }

        private async void Core_NavigationCompleted(
            Microsoft.Web.WebView2.Core.CoreWebView2 sender,
            Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs args)
        {
            if (!args.IsSuccess)
            {
                SectionTitle.Text = "No se pudo conectar con YouTube Music.";
                LoadingRing.IsActive = false;
                return;
            }

            try
            {
                await sender.ExecuteScriptAsync(EngineScript);
            }
            catch
            {
            }

            // Si volvió a YouTube Music después de iniciar sesión, cerramos el panel de Login automáticamente.
            if (LoginDrawer.Visibility == Visibility.Visible
                && sender.Source.StartsWith(HomeUrl, StringComparison.OrdinalIgnoreCase)
                && !sender.Source.Contains("signin"))
            {
                LoginProgressRing.IsActive = false;
                LoginStatusText.Text = "¡Sesión iniciada!";
                CloseLoginDrawer();
            }

            await RefreshTrackListAsync(waitForChange: false);
            await ExtractChipsFromEngineAsync();
        }

        private static ImageSource MakeCover(string url)
        {
            if (!string.IsNullOrWhiteSpace(url)
                && url.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                && Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                return new BitmapImage(uri);
            }

            return DefaultCover;
        }

        private async Task ExtractChipsFromEngineAsync(string refocusLabel = null)
        {
            var raw = await RunScriptAsync("window.__ytmExtractChips?window.__ytmExtractChips():'[]'");
            if (string.IsNullOrEmpty(raw) || raw == "null") return;
            try
            {
                var arr = JsonArray.Parse(JsonValue.Parse(raw).GetString());
                ChipsPanel.Children.Clear();
                Button toFocus = null;
                foreach (var item in arr)
                {
                    var obj = item.GetObject();
                    var idx = (int)obj.GetNamedNumber("idx", 0);
                    var label = obj.GetNamedString("label", "");
                    var isSel = obj.GetNamedBoolean("selected", false)
                        || (!string.IsNullOrEmpty(refocusLabel) && string.Equals(label, refocusLabel, StringComparison.OrdinalIgnoreCase));
                    var btn = new Button
                    {
                        Style = (Style)Resources["TabPill"],
                        Height = 28,
                        Padding = new Thickness(12, 0, 12, 0),
                        FontSize = 11,
                        Content = label,
                        Background = new SolidColorBrush(isSel
                            ? Color.FromArgb(0x45, 0xFF, 0x00, 0x33)
                            : Color.FromArgb(0x1A, 0xFF, 0xFF, 0xFF)),
                    };
                    if (!string.IsNullOrEmpty(refocusLabel) && string.Equals(label, refocusLabel, StringComparison.OrdinalIgnoreCase))
                    {
                        toFocus = btn;
                    }

                    btn.Click += async (_, __) =>
                    {
                        SectionTitle.Text = $"Cargando {label}…";
                        LoadingRing.IsActive = true;
                        await RunScriptAsync($"window.__ytmClickChip&&window.__ytmClickChip({idx})");
                        await RefreshTrackListAsync(waitForChange: true, forcedLabel: label);
                        await ExtractChipsFromEngineAsync(refocusLabel: label);
                    };
                    ChipsPanel.Children.Add(btn);
                }

                ChipsScroller.Visibility = ChipsPanel.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                if (toFocus != null)
                {
                    toFocus.Focus(FocusState.Programmatic);
                }
            }
            catch
            {
            }
        }

        private async Task RefreshTrackListAsync(bool waitForChange, string forcedLabel = null)
        {
            LoadingRing.IsActive = true;
            var prevFirst = _lastFirstTitle;
            for (var attempt = 0; attempt < 10; attempt++)
            {
                await Task.Delay(attempt == 0 ? 220 : 280);
                var count = await ExtractTracksFromEngineAsync(waitForChange && attempt < 7 ? prevFirst : null, forcedLabel);
                if (count > 0)
                {
                    LoadingRing.IsActive = false;
                    return;
                }
            }

            LoadingRing.IsActive = false;
            if (_tracks.Count == 0)
            {
                SectionTitle.Text = "No hay canciones en esta vista. Prueba otra categoría o busca arriba.";
            }
        }

        private async Task<int> ExtractTracksFromEngineAsync(string ignoreIfFirstEquals, string forcedLabel)
        {
            var raw = await RunScriptAsync("window.__ytmExtract?window.__ytmExtract():'{}'");
            if (string.IsNullOrEmpty(raw) || raw == "null") return 0;

            try
            {
                var root = JsonObject.Parse(JsonValue.Parse(raw).GetString());
                var arr = root.GetNamedArray("items", new JsonArray());
                if (arr.Count == 0) return 0;

                var firstTitle = arr[0].GetObject().GetNamedString("title", "");
                if (!string.IsNullOrEmpty(ignoreIfFirstEquals)
                    && string.Equals(firstTitle, ignoreIfFirstEquals, StringComparison.Ordinal))
                {
                    return 0;
                }

                _lastFirstTitle = firstTitle;
                var isPlaylistPage = root.GetNamedBoolean("isPlaylistPage", false);
                var headerTitle = root.GetNamedString("headerTitle", "");
                PlayAllButton.Visibility = isPlaylistPage ? Visibility.Visible : Visibility.Collapsed;

                _tracks.Clear();
                foreach (var item in arr)
                {
                    var obj = item.GetObject();
                    _tracks.Add(new TrackItem
                    {
                        Index = (int)obj.GetNamedNumber("idx", 0),
                        Title = obj.GetNamedString("title", "Sin título"),
                        Artist = obj.GetNamedString("artist", "YouTube Music"),
                        Cover = MakeCover(obj.GetNamedString("thumb", "")),
                        IsContainer = obj.GetNamedBoolean("isContainer", false),
                        BadgeText = obj.GetNamedString("badge", "LISTA"),
                    });
                }

                var src = MusicEngine.CoreWebView2?.Source ?? "";
                if (!string.IsNullOrWhiteSpace(forcedLabel))
                {
                    SectionTitle.Text = $"{forcedLabel} ({_tracks.Count})";
                }
                else if (isPlaylistPage && !string.IsNullOrWhiteSpace(headerTitle))
                {
                    SectionTitle.Text = $"{headerTitle} ({_tracks.Count})";
                }
                else if (src.Contains("/search?"))
                {
                    SectionTitle.Text = $"Resultados ({_tracks.Count})";
                }
                else if (src.Contains("/explore"))
                {
                    SectionTitle.Text = $"Explorar ({_tracks.Count})";
                }
                else if (src.Contains("/library"))
                {
                    SectionTitle.Text = $"Tu Biblioteca ({_tracks.Count})";
                }
                else
                {
                    SectionTitle.Text = $"Inicio ({_tracks.Count})";
                }

                return _tracks.Count;
            }
            catch
            {
                return 0;
            }
        }

        // ───────────────────────── Navegación SPA (sin cortar la música ni abrir "¿Abandonar sitio?") ─────────────────────────

        private void HighlightTab(Button active)
        {
            var normal = new SolidColorBrush(Color.FromArgb(0x1A, 0xFF, 0xFF, 0xFF));
            var selected = new SolidColorBrush(Color.FromArgb(0x3D, 0xFF, 0x00, 0x33));
            HomeTab.Background = active == HomeTab ? selected : normal;
            ExploreTab.Background = active == ExploreTab ? selected : normal;
            LibraryTab.Background = active == LibraryTab ? selected : normal;
            AccountTab.Background = active == AccountTab ? selected : normal;
        }

        private async Task NavigateSpaSectionAsync(string section, string label, string fallbackUrl)
        {
            QueueDrawer.Visibility = Visibility.Collapsed;
            LoginDrawer.Visibility = Visibility.Collapsed;

            PlayAllButton.Visibility = Visibility.Collapsed;
            SectionTitle.Text = $"Cargando {label}…";
            LoadingRing.IsActive = true;

            var src = MusicEngine.CoreWebView2?.Source ?? "";
            if (!src.StartsWith(HomeUrl, StringComparison.OrdinalIgnoreCase))
            {
                MusicEngine.CoreWebView2?.Navigate(fallbackUrl);
                return;
            }

            var res = await RunScriptAsync($"window.__ytmNavSpa?window.__ytmNavSpa('{section}'):'fallback'");
            if (res == null || res.Contains("fallback"))
            {
                MusicEngine.CoreWebView2?.Navigate(fallbackUrl);
                return;
            }

            await RefreshTrackListAsync(waitForChange: true);
            await ExtractChipsFromEngineAsync();
        }

        private void BackTab_Click(object sender, RoutedEventArgs e)
        {
            HandleBackAction();
        }

        private async void HomeTab_Click(object sender, RoutedEventArgs e)
        {
            HighlightTab(HomeTab);
            await NavigateSpaSectionAsync("home", "Inicio", HomeUrl);
        }

        private void ShowStaticSectionChips((string Label, string BrowseId)[] items, string selectedLabel)
        {
            ChipsPanel.Children.Clear();
            Button toFocus = null;
            foreach (var entry in items)
            {
                var isSel = string.Equals(entry.Label, selectedLabel, StringComparison.OrdinalIgnoreCase);
                var btn = new Button
                {
                    Style = (Style)Resources["TabPill"],
                    Height = 28,
                    Padding = new Thickness(12, 0, 12, 0),
                    FontSize = 11,
                    Content = entry.Label,
                    Background = new SolidColorBrush(isSel
                        ? Color.FromArgb(0x45, 0xFF, 0x00, 0x33)
                        : Color.FromArgb(0x1A, 0xFF, 0xFF, 0xFF)),
                };
                if (isSel) toFocus = btn;
                var cap = entry;
                btn.Click += async (_, __) =>
                {
                    SectionTitle.Text = $"Cargando {cap.Label}…";
                    LoadingRing.IsActive = true;
                    var encoded = JsonValue.CreateStringValue(cap.BrowseId).Stringify();
                    await RunScriptAsync($"window.__ytmNavBrowseId&&window.__ytmNavBrowseId({encoded})");
                    await RefreshTrackListAsync(waitForChange: true, forcedLabel: cap.Label);
                    ShowStaticSectionChips(items, cap.Label);
                };
                ChipsPanel.Children.Add(btn);
            }

            ChipsScroller.Visibility = Visibility.Visible;
            toFocus?.Focus(FocusState.Programmatic);
        }

        private async void ExploreTab_Click(object sender, RoutedEventArgs e)
        {
            HighlightTab(ExploreTab);
            await NavigateSpaSectionAsync("explore", "Explorar", "https://music.youtube.com/explore");
            ShowStaticSectionChips(new[]
            {
                ("Todo", "FEmusic_explore"),
                ("Novedades", "FEmusic_new_releases"),
                ("Éxitos", "FEmusic_charts"),
                ("Géneros", "FEmusic_moods_and_genres"),
                ("Podcasts", "FEmusic_non_music_audio"),
            }, "Todo");
        }

        private async void LibraryTab_Click(object sender, RoutedEventArgs e)
        {
            HighlightTab(LibraryTab);
            await NavigateSpaSectionAsync("library", "Biblioteca", "https://music.youtube.com/library/playlists");
            ShowStaticSectionChips(new[]
            {
                ("Playlists", "FEmusic_liked_playlists"),
                ("Canciones", "FEmusic_liked_videos"),
                ("Álbumes", "FEmusic_liked_albums"),
                ("Artistas", "FEmusic_library_corpus_track_artists"),
                ("Historial", "FEmusic_history"),
            }, "Playlists");
        }

        private void AccountTab_Click(object sender, RoutedEventArgs e)
        {
            QueueDrawer.Visibility = Visibility.Collapsed;
            HighlightTab(AccountTab);
            if (_isSignedIn)
            {
                LoginDrawerTitle.Text = "Tu cuenta de YouTube Music";
                LoginFormPanel.Visibility = Visibility.Collapsed;
                AccountInfoPanel.Visibility = Visibility.Visible;
                AccountSummaryText.Text = "Sesión iniciada correctamente. Tus mixes, historial y biblioteca ya están sincronizados.";
                LoginDrawer.Visibility = Visibility.Visible;
                AccountGoLibraryBtn.Focus(FocusState.Programmatic);
            }
            else
            {
                LoginDrawerTitle.Text = "Iniciar sesión en YouTube Music";
                AccountInfoPanel.Visibility = Visibility.Collapsed;
                LoginFormPanel.Visibility = Visibility.Visible;
                LoginStatusText.Text = "Introduce tu correo y contraseña de Google. El mando no se bloqueará.";
                LoginDrawer.Visibility = Visibility.Visible;
                EmailBox.Focus(FocusState.Programmatic);
            }
        }

        private async void AccountGoLibrary_Click(object sender, RoutedEventArgs e)
        {
            LoginDrawer.Visibility = Visibility.Collapsed;
            HighlightTab(LibraryTab);
            await NavigateSpaSectionAsync("library", "Biblioteca", "https://music.youtube.com/library/playlists");
        }

        private void SignOutBtn_Click(object sender, RoutedEventArgs e)
        {
            _isSignedIn = false;
            AccountTab.Content = "Acceder";
            LoginDrawer.Visibility = Visibility.Collapsed;
            HighlightTab(HomeTab);
            MusicEngine.CoreWebView2?.Navigate("https://music.youtube.com/logout");
            HomeTab.Focus(FocusState.Programmatic);
        }

        private void CancelLoginBtn_Click(object sender, RoutedEventArgs e) => CloseLoginDrawer();

        private void CloseLoginDrawer()
        {
            LoginDrawer.Visibility = Visibility.Collapsed;
            LoginProgressRing.IsActive = false;
            HighlightTab(HomeTab);
            var src = MusicEngine.CoreWebView2?.Source ?? "";
            if (!src.StartsWith(HomeUrl, StringComparison.OrdinalIgnoreCase))
            {
                MusicEngine.CoreWebView2?.Navigate(HomeUrl);
            }

            HomeTab.Focus(FocusState.Programmatic);
        }

        private void EmailBox_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                PasswordBox.Focus(FocusState.Programmatic);
            }
        }

        private void PasswordBox_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                _ = SubmitNativeLoginAsync();
            }
        }

        private async void LoginSubmitBtn_Click(object sender, RoutedEventArgs e) => await SubmitNativeLoginAsync();

        private async Task SubmitNativeLoginAsync()
        {
            var email = EmailBox.Text?.Trim();
            var pass = PasswordBox.Password;
            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(pass))
            {
                LoginStatusText.Text = "Escribe tu correo y contraseña.";
                return;
            }

            var core = MusicEngine.CoreWebView2;
            if (core == null) return;

            LoginProgressRing.IsActive = true;
            LoginSubmitBtn.IsEnabled = false;
            LoginStatusText.Text = "Conectando con Google…";
            try
            {
                var fullEmail = email.Contains("@") ? email : (email + "@gmail.com");
                core.Navigate(SignInUrl + "&Email=" + Uri.EscapeDataString(fullEmail));
                var emailJson = JsonValue.CreateStringValue(fullEmail).Stringify();
                var passJson = JsonValue.CreateStringValue(pass).Stringify();

                // Paso 1: si aparece el selector de cuentas (tras cerrar sesión), selecciona la cuenta o "Usar otra cuenta"; si no, llena el campo de correo
                var emailSent = false;
                for (var i = 0; i < 24; i++)
                {
                    await Task.Delay(450);
                    var r = await RunScriptAsync($@"(()=>{{
                        const setVal=(el,v)=>{{
                            const s=Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set;
                            s.call(el,v);
                            el.dispatchEvent(new Event('input',{{bubbles:true}}));
                            el.dispatchEvent(new Event('change',{{bubbles:true}}));
                        }};
                        const targetEmail=({emailJson}).toLowerCase();
                        const shortEmail=targetEmail.split('@')[0];
                        const passInp=document.querySelector('input[type=""password""]:not([aria-hidden=""true""])');
                        if(passInp&&passInp.offsetParent!==null)return 'already_pass';
                        const inp=document.querySelector('input[type=""email""],input[name=""identifier""]');
                        if(inp&&inp.offsetParent!==null){{
                            inp.focus();setVal(inp,{emailJson});
                            const btn=document.querySelector('#identifierNext button,#identifierNext');
                            if(btn)btn.click();
                            return 'ok';
                        }}
                        const saved=[...document.querySelectorAll('[data-identifier],[data-email]')].find(el=>{{
                            const id=(el.getAttribute('data-identifier')||el.getAttribute('data-email')||'').toLowerCase();
                            return id===targetEmail||id.startsWith(shortEmail+'@');
                        }});
                        if(saved){{(saved.closest('[role=""link""],li,button')||saved).click();return 'ok';}}
                        const other=[...document.querySelectorAll('li,div[role=""link""],button')].find(el=>/usar otra cuenta|use another account/i.test(el.innerText||''));
                        if(other){{other.click();return 'wait';}}
                        return 'wait';
                    }})()");
                    if (r != null && (r.Contains("ok") || r.Contains("already_pass")))
                    {
                        emailSent = true;
                        break;
                    }
                }

                if (!emailSent)
                {
                    var pageHint = await ReadGooglePromptAsync();
                    LoginStatusText.Text = string.IsNullOrWhiteSpace(pageHint)
                        ? "No cargó el formulario de Google. Intenta de nuevo."
                        : $"Google: {pageHint}";
                    return;
                }

                LoginStatusText.Text = "Enviando contraseña…";

                // Paso 2: esperar campo de contraseña y enviarlo
                var passSent = false;
                for (var i = 0; i < 20; i++)
                {
                    await Task.Delay(500);
                    var r = await RunScriptAsync($@"(()=>{{
                        const setVal=(el,v)=>{{
                            const s=Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set;
                            s.call(el,v);
                            el.dispatchEvent(new Event('input',{{bubbles:true}}));
                            el.dispatchEvent(new Event('change',{{bubbles:true}}));
                        }};
                        const inp=document.querySelector('input[type=""password""]:not([aria-hidden=""true""])');
                        if(!inp||inp.offsetParent===null)return 'wait';
                        inp.focus();setVal(inp,{passJson});
                        const btn=document.querySelector('#passwordNext button,#passwordNext');
                        if(btn)btn.click();
                        return 'ok';
                    }})()");
                    if (r != null && r.Contains("ok"))
                    {
                        passSent = true;
                        break;
                    }
                }

                if (!passSent)
                {
                    var pageHint = await ReadGooglePromptAsync();
                    LoginStatusText.Text = string.IsNullOrWhiteSpace(pageHint)
                        ? "Google no mostró el campo de contraseña (revisa el correo o si pidió verificación)."
                        : $"Google: {pageHint}";
                    return;
                }

                LoginStatusText.Text = "Verificando con Google…";
                PasswordBox.Password = "";

                for (var i = 0; i < 40; i++)
                {
                    await Task.Delay(1000);
                    var src = core.Source ?? "";
                    if (src.StartsWith(HomeUrl, StringComparison.OrdinalIgnoreCase) && !src.Contains("signin"))
                    {
                        LoginStatusText.Text = "¡Sesión iniciada!";
                        CloseLoginDrawer();
                        return;
                    }

                    if (i % 2 == 1)
                    {
                        var pageHint = await ReadGooglePromptAsync();
                        if (!string.IsNullOrWhiteSpace(pageHint))
                        {
                            LoginStatusText.Text = $"Google: {pageHint}";
                        }
                    }
                }

                LoginStatusText.Text = "Sigue esperando aprobación en Google. Puedes cerrar con B y volver luego.";
            }
            catch (Exception ex)
            {
                LoginStatusText.Text = "Error: " + ex.Message;
            }
            finally
            {
                LoginProgressRing.IsActive = false;
                LoginSubmitBtn.IsEnabled = true;
            }
        }

        private async Task<string> ReadGooglePromptAsync()
        {
            var raw = await RunScriptAsync(@"(()=>{
                const err=[...document.querySelectorAll('[aria-live=""assertive""],[jsname=""B34EJ""]')].map(e=>(e.innerText||'').trim()).filter(Boolean)[0]||'';
                if(err)return err;
                const num=document.querySelector('samp')?.innerText?.trim()||'';
                const h1=document.querySelector('h1')?.innerText?.trim()||'';
                if(num)return `${h1} — Toca el número ${num} en tu teléfono`;
                return h1;
            })()");
            if (string.IsNullOrEmpty(raw) || raw == "null") return "";
            try { return JsonValue.Parse(raw).GetString(); } catch { return ""; }
        }

        // ───────────────────────── Buscador y selección de canciones / mixes ─────────────────────────

        private void SearchBox_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
            }
        }

        private void SearchBtn_Click(object sender, RoutedEventArgs e) => RunSearch();

        private void ClearSearchBtn_Click(object sender, RoutedEventArgs e)
        {
            SearchBox.Text = "";
            SearchBox.Focus(FocusState.Programmatic);
        }

        private async void RunSearch()
        {
            var q = SearchBox.Text?.Trim();
            if (string.IsNullOrEmpty(q) || MusicEngine.CoreWebView2 == null) return;

            _lastSearchAt = DateTime.UtcNow;
            try { CoreInputView.GetForCurrentView().TryHide(); } catch { }
            QueueDrawer.Visibility = Visibility.Collapsed;
            LoginDrawer.Visibility = Visibility.Collapsed;

            SectionTitle.Text = $"Buscando \"{q}\"…";
            LoadingRing.IsActive = true;
            var encoded = JsonValue.CreateStringValue(q).Stringify();
            var res = await RunScriptAsync($"window.__ytmSearchSpa?window.__ytmSearchSpa({encoded}):'fallback'");
            if (res == null || res.Contains("fallback"))
            {
                MusicEngine.CoreWebView2.Navigate(HomeUrl + "search?q=" + Uri.EscapeDataString(q));
            }
            else
            {
                await RefreshTrackListAsync(waitForChange: true);
                await ExtractChipsFromEngineAsync();
            }
        }

        private async void TracksList_ItemClick(object sender, ItemClickEventArgs e)
        {
            if ((DateTime.UtcNow - _lastSearchAt).TotalMilliseconds < 1200) return;
            if (!(e.ClickedItem is TrackItem track)) return;

            FullTrackTitle.Text = CompactTrackTitle.Text = track.Title;
            FullTrackArtist.Text = CompactTrackArtist.Text = track.Artist;
            await RunScriptAsync($"window.__ytmPlay&&window.__ytmPlay({track.Index})");
            await Task.Delay(700);
            await UpdateMediaStateAsync();
        }

        private async void PlayAllButton_Click(object sender, RoutedEventArgs e)
        {
            await RunScriptAsync("window.__ytmPlayAll&&window.__ytmPlayAll()");
            await Task.Delay(700);
            await UpdateMediaStateAsync();
        }

        // ───────────────────────── Panel desplegable de Cola (abajo / compacto) ─────────────────────────

        private async void QueueDrawerToggle_Click(object sender, RoutedEventArgs e)
        {
            if (QueueDrawer.Visibility == Visibility.Visible)
            {
                CloseQueueDrawer();
                return;
            }

            await OpenQueueDrawerAsync();
        }

        private void CloseQueueDrawer()
        {
            QueueDrawer.Visibility = Visibility.Collapsed;
            if (_isCompactMode)
            {
                LayoutRoot.Background = new SolidColorBrush(Colors.Transparent);
                if (_widget != null)
                {
                    try { _ = _widget.TryResizeWindowAsync(new Windows.Foundation.Size(CompactWidth, CompactHeight)); } catch { }
                }
                _ = Dispatcher.RunAsync(CoreDispatcherPriority.Low, () => CompactPlayPauseBtn.Focus(FocusState.Programmatic));
            }
            else
            {
                _ = Dispatcher.RunAsync(CoreDispatcherPriority.Low, () => TracksList.Focus(FocusState.Programmatic));
            }
        }

        private async Task OpenQueueDrawerAsync()
        {
            if (_isCompactMode)
            {
                LayoutRoot.Background = (Brush)Resources["SurfaceBg"];
                if (_widget != null)
                {
                    try { _ = _widget.TryResizeWindowAsync(new Windows.Foundation.Size(CompactWidth, 380)); } catch { }
                }
            }

            QueueDrawer.Visibility = Visibility.Visible;
            QueueHeaderTitle.Text = "Cargando cola…";
            _queue.Clear();

            for (var attempt = 0; attempt < 5; attempt++)
            {
                var raw = await RunScriptAsync("window.__ytmExtractQueue?window.__ytmExtractQueue():'[]'");
                if (!string.IsNullOrEmpty(raw) && raw != "null")
                {
                    try
                    {
                        var arr = JsonArray.Parse(JsonValue.Parse(raw).GetString());
                        if (arr.Count > 0)
                        {
                            foreach (var item in arr)
                            {
                                var obj = item.GetObject();
                                _queue.Add(new TrackItem
                                {
                                    Index = (int)obj.GetNamedNumber("idx", 0),
                                    Title = obj.GetNamedString("title", "Sin título"),
                                    Artist = obj.GetNamedString("artist", "En cola"),
                                    Cover = MakeCover(obj.GetNamedString("thumb", "")),
                                });
                            }
                            break;
                        }
                    }
                    catch
                    {
                    }
                }
                await Task.Delay(350);
            }

            QueueHeaderTitle.Text = _queue.Count > 0
                ? $"A continuación en la cola ({_queue.Count})"
                : "Cola vacía — reproduce una canción primero";
            (_queue.Count > 0 ? (Control)QueueList : CloseQueueButton).Focus(FocusState.Programmatic);
        }

        private void CloseQueueButton_Click(object sender, RoutedEventArgs e) => CloseQueueDrawer();

        private async void QueueList_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (!(e.ClickedItem is TrackItem track)) return;
            await RunScriptAsync($"window.__ytmPlayQueue&&window.__ytmPlayQueue({track.Index})");
            CloseQueueDrawer();
            await Task.Delay(600);
            await UpdateMediaStateAsync();
        }

        // ───────────────────────── Mando ─────────────────────────

        private async void GamepadTimer_Tick(object sender, object e)
        {
            if (Gamepad.Gamepads.Count == 0 || MusicEngine.CoreWebView2 == null)
            {
                _prevButtons = GamepadButtons.None;
                return;
            }

            GamepadReading reading;
            try { reading = Gamepad.Gamepads[0].GetCurrentReading(); } catch { return; }

            var cur = reading.Buttons;
            var pressed = cur & ~_prevButtons;
            _prevButtons = cur;

            if (pressed.HasFlag(GamepadButtons.X))
            {
                await ToggleMuteAsync();
            }
            else if (pressed.HasFlag(GamepadButtons.Y) && !_isCompactMode && LoginDrawer.Visibility != Visibility.Visible)
            {
                QueueDrawer.Visibility = Visibility.Collapsed;
                SearchBox.Focus(FocusState.Pointer);
                SearchBox.SelectAll();
                try { CoreInputView.GetForCurrentView().TryShow(); } catch { }
            }
            else if (pressed.HasFlag(GamepadButtons.RightThumbstick))
            {
                await ExecutePlayerCommandAsync("play-pause-button");
            }

            var now = DateTime.UtcNow;
            if (Math.Abs(reading.RightThumbstickY) > 0.4 && Math.Abs(reading.RightThumbstickY) >= Math.Abs(reading.RightThumbstickX) && now >= _triggerAt)
            {
                _triggerAt = now.AddMilliseconds(120);
                await ChangeVolumeAsync(reading.RightThumbstickY > 0 ? 5 : -5);
            }
            else if (Math.Abs(reading.RightThumbstickX) > 0.65 && Math.Abs(reading.RightThumbstickX) > Math.Abs(reading.RightThumbstickY) && now >= _trackSkipAt)
            {
                _trackSkipAt = now.AddMilliseconds(450);
                await ExecutePlayerCommandAsync(reading.RightThumbstickX > 0 ? "next-button" : "previous-button");
            }
        }

        // ───────────────────────── Modo Compacto / Completo (nunca se bloquea) ─────────────────────────

        private void ModeToggleButton_Click(object sender, RoutedEventArgs e) => SafeToggleCompactMode();

        private void ToggleMode()
        {
            _isCompactMode = !_isCompactMode;
            QueueDrawer.Visibility = Visibility.Collapsed;
            LoginDrawer.Visibility = Visibility.Collapsed;

            ModeToggleButton.Content = _isCompactMode ? "\uE740" : "\uE73F";

            if (_isCompactMode)
            {
                LayoutRoot.Background = new SolidColorBrush(Colors.Transparent);
                HeaderBar.Visibility = Visibility.Collapsed;
                NativeListSurface.Visibility = Visibility.Collapsed;
                SearchBarRow.Visibility = Visibility.Collapsed;
                FullPlayerPanel.Visibility = Visibility.Collapsed;
                GamepadHints.Visibility = Visibility.Collapsed;
                CompactPlayerSurface.Visibility = Visibility.Visible;
                _ = Dispatcher.RunAsync(CoreDispatcherPriority.Low, () => CompactPlayPauseBtn.Focus(FocusState.Programmatic));
            }
            else
            {
                LayoutRoot.Background = (Brush)Resources["SurfaceBg"];
                CompactPlayerSurface.Visibility = Visibility.Collapsed;
                HeaderBar.Visibility = Visibility.Visible;
                SearchBarRow.Visibility = Visibility.Visible;
                NativeListSurface.Visibility = Visibility.Visible;
                FullPlayerPanel.Visibility = Visibility.Visible;
                GamepadHints.Visibility = Visibility.Visible;
                _ = Dispatcher.RunAsync(CoreDispatcherPriority.Low, () => HomeTab.Focus(FocusState.Programmatic));
            }

            if (_widget != null)
            {
                try
                {
                    var size = _isCompactMode
                        ? new Windows.Foundation.Size(CompactWidth, CompactHeight)
                        : new Windows.Foundation.Size(FullWidth, FullHeight);
                    _ = _widget.TryResizeWindowAsync(size);
                }
                catch
                {
                }
            }
        }

        // ───────────────────────── Controles multimedia y sincronización ─────────────────────────

        private void ConfigureMediaAndTimers()
        {
            _mediaControls = SystemMediaTransportControls.GetForCurrentView();
            _mediaControls.IsEnabled = true;
            _mediaControls.IsPlayEnabled = true;
            _mediaControls.IsPauseEnabled = true;
            _mediaControls.IsPreviousEnabled = true;
            _mediaControls.IsNextEnabled = true;
            _mediaControls.DisplayUpdater.Type = MediaPlaybackType.Music;
            _mediaControls.ButtonPressed += async (s, a) =>
            {
                await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, async () =>
                {
                    if (a.Button == SystemMediaTransportControlsButton.Next) await ExecutePlayerCommandAsync("next-button");
                    else if (a.Button == SystemMediaTransportControlsButton.Previous) await ExecutePlayerCommandAsync("previous-button");
                    else await ExecutePlayerCommandAsync("play-pause-button");
                });
            };

            _syncTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _syncTimer.Tick += async (_, __) => await UpdateMediaStateAsync();
            _syncTimer.Start();

            _seekTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _seekTimer.Tick += async (_, __) =>
            {
                _seekTimer.Stop();
                var v = _pendingSeek.ToString(CultureInfo.InvariantCulture);
                await RunScriptAsync($"(()=>{{const v=document.querySelector('video');if(v)v.currentTime={v};}})()");
            };

            _gamepadTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            _gamepadTimer.Tick += GamepadTimer_Tick;
            _gamepadTimer.Start();
        }

        private async Task<string> RunScriptAsync(string js)
        {
            var core = MusicEngine.CoreWebView2;
            if (core == null) return null;
            try { return await core.ExecuteScriptAsync(js); } catch { return null; }
        }

        private void Shuffle_Click(object sender, RoutedEventArgs e)
        {
            _shuffleTapCount++;
            if (_shuffleTapCount == 1)
            {
                _shuffleTapTimer.Stop();
                _shuffleTapTimer.Start();
            }
            else if (_shuffleTapCount >= 2)
            {
                _shuffleTapTimer.Stop();
                _shuffleTapCount = 0;
                _ = TriggerSurpriseTrackAsync();
            }
        }

        private void ShuffleTapTimer_Tick(object sender, object e)
        {
            _shuffleTapTimer.Stop();
            _shuffleTapCount = 0;
            _isShuffleOn = !_isShuffleOn;
            UpdateShuffleVisual(_isShuffleOn);
        }

        private async Task TriggerSurpriseTrackAsync()
        {
            SectionTitle.Text = "🎲 Sorpréndeme…";
            await RunScriptAsync("window.__ytmPlayRandomSurprise&&window.__ytmPlayRandomSurprise()");
            await Task.Delay(700);
            await UpdateMediaStateAsync();
        }

        private void UpdateShuffleVisual(bool active)
        {
            var bg = new SolidColorBrush(active
                ? Color.FromArgb(0xFF, 0xFF, 0x00, 0x33)
                : Color.FromArgb(0x1C, 0xFF, 0xFF, 0xFF));
            var border = new SolidColorBrush(active
                ? Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF)
                : Color.FromArgb(0x00, 0x00, 0x00, 0x00));
            var thick = new Thickness(active ? 1.5 : 0);
            ShuffleBtn.Background = bg;
            ShuffleBtn.BorderBrush = border;
            ShuffleBtn.BorderThickness = thick;
            CompactShuffleBtn.Background = bg;
            CompactShuffleBtn.BorderBrush = border;
            CompactShuffleBtn.BorderThickness = thick;
        }

        private async void SkipAdBtn_Click(object sender, RoutedEventArgs e)
        {
            var core = MusicEngine.CoreWebView2;
            if (core == null) return;
            try
            {
                var raw = await RunScriptAsync(@"(()=>{
                    const sels=['button.ytp-skip-ad-button','button.ytp-ad-skip-button-modern','button.ytp-ad-skip-button','[id^=""skip-button""] button','.ytp-skip-ad-button','.ytp-ad-skip-button-modern','.ytp-ad-skip-button'];
                    for(const s of sels){
                        const el=document.querySelector(s);
                        if(el&&el.offsetParent!==null){
                            const t=el.closest('button')||el;
                            const r=t.getBoundingClientRect();
                            if(r.width>0&&r.height>0){
                                return JSON.stringify({x:Math.round(r.left+r.width/2),y:Math.round(r.top+r.height/2)});
                            }
                        }
                    }
                    return '';
                })()");
                if (!string.IsNullOrEmpty(raw) && raw != "null")
                {
                    var json = JsonValue.Parse(raw).GetString();
                    if (!string.IsNullOrEmpty(json))
                    {
                        var pt = JsonObject.Parse(json);
                        var x = pt.GetNamedNumber("x", 0);
                        var y = pt.GetNamedNumber("y", 0);
                        if (x > 0 && y > 0)
                        {
                            var press = new JsonObject
                            {
                                ["type"] = JsonValue.CreateStringValue("mousePressed"),
                                ["x"] = JsonValue.CreateNumberValue(x),
                                ["y"] = JsonValue.CreateNumberValue(y),
                                ["button"] = JsonValue.CreateStringValue("left"),
                                ["clickCount"] = JsonValue.CreateNumberValue(1),
                            }.Stringify();
                            var release = new JsonObject
                            {
                                ["type"] = JsonValue.CreateStringValue("mouseReleased"),
                                ["x"] = JsonValue.CreateNumberValue(x),
                                ["y"] = JsonValue.CreateNumberValue(y),
                                ["button"] = JsonValue.CreateStringValue("left"),
                                ["clickCount"] = JsonValue.CreateNumberValue(1),
                            }.Stringify();
                            await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", press);
                            await Task.Delay(35);
                            await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", release);
                        }
                    }
                }
            }
            catch
            {
            }

            SkipAdBtn.Visibility = CompactSkipAdBtn.Visibility = Visibility.Collapsed;
            await Task.Delay(400);
            await UpdateMediaStateAsync();
        }

        private async void Prev_Click(object sender, RoutedEventArgs e) => await ExecutePlayerCommandAsync("previous-button");
        private async void PlayPause_Click(object sender, RoutedEventArgs e) => await ExecutePlayerCommandAsync("play-pause-button");
        private async void Next_Click(object sender, RoutedEventArgs e) => await ExecutePlayerCommandAsync("next-button");
        private async void VolDown_Click(object sender, RoutedEventArgs e) => await ChangeVolumeAsync(-5);
        private async void VolUp_Click(object sender, RoutedEventArgs e) => await ChangeVolumeAsync(5);

        private async Task ToggleMuteAsync()
        {
            if (_isMuted)
            {
                _isMuted = false;
                _volume = _volumeBeforeMute > 0 ? _volumeBeforeMute : 50;
            }
            else
            {
                _isMuted = true;
                _volumeBeforeMute = _volume > 0 ? _volume : 50;
                _volume = 0;
            }

            VolumeText.Text = _isMuted ? "🔇" : $"{(int)Math.Round(_volume)}%";
            var val = (_volume / 100.0).ToString(CultureInfo.InvariantCulture);
            var flag = _isMuted ? "true" : "false";
            await RunScriptAsync(
                $"(()=>{{window.__ytmUserMuted={flag};const p=document.getElementById('movie_player');const v=document.querySelector('video');" +
                $"const val={val};if(p&&p.setVolume){{p.setVolume(Math.round(val*100));if(val===0&&p.mute)p.mute();else if(val>0&&p.unMute)p.unMute();}}" +
                "else if(v){v.volume=val;v.muted=val===0;}})()");
        }

        private async Task ChangeVolumeAsync(double delta)
        {
            _isMuted = false;
            _volume = Math.Max(0, Math.Min(100, _volume + delta));
            VolumeText.Text = $"{(int)Math.Round(_volume)}%";
            var val = (_volume / 100.0).ToString(CultureInfo.InvariantCulture);
            await RunScriptAsync(
                $"(()=>{{window.__ytmUserMuted=false;const p=document.getElementById('movie_player');const v=document.querySelector('video');" +
                $"const val={val};if(p&&p.setVolume){{p.setVolume(Math.round(val*100));if(val>0&&p.unMute)p.unMute();}}" +
                "else if(v){v.volume=val;v.muted=val===0;}})()");
        }

        private async Task ExecutePlayerCommandAsync(string btnClass)
        {
            await RunScriptAsync(
                $"(()=>{{const p=document.querySelector('ytmusic-player-bar');const b=p&&p.querySelector('.{btnClass}');" +
                "if(b&&!b.disabled){b.click();return true;}" +
                $"if('{btnClass}'==='play-pause-button'){{const v=document.querySelector('video');if(v&&v.src){{v.paused?v.play():v.pause();return true;}}}}" +
                "return false;})()");
            await UpdateMediaStateAsync();
        }

        private async Task UpdateMediaStateAsync()
        {
            if (MusicEngine.CoreWebView2 == null || _mediaControls == null) return;
            try
            {
                var raw = await RunScriptAsync(
                    "(()=>{const p=document.querySelector('ytmusic-player-bar');const v=document.querySelector('video');" +
                    "const txt=(r,s)=>{if(!r)return '';for(const k of s){const e=r.querySelector(k);const t=(e&&(e.innerText||e.textContent)||'').trim();if(t)return t;}return '';};" +
                    "const img=p&&p.querySelector('#thumbnail img,img');const m=navigator.mediaSession&&navigator.mediaSession.metadata;" +
                    "const art=m&&m.artwork&&m.artwork.length?m.artwork[m.artwork.length-1].src:'';" +
                    "const signedIn=!!document.querySelector('ytmusic-settings-button img#img')&&!document.querySelector('a.sign-in-link');" +
                    "const shBtn=p&&p.querySelector('.shuffle,[aria-label*=\"Aleatorio\"],[aria-label*=\"Shuffle\"]');" +
                    "const shuffle=!!(shBtn&&(shBtn.getAttribute('aria-pressed')==='true'||shBtn.hasAttribute('active')||shBtn.classList.contains('active')));" +
                    "const skipEl=document.querySelector('button.ytp-skip-ad-button,button.ytp-ad-skip-button-modern,button.ytp-ad-skip-button,[id^=\"skip-button\"] button,.ytp-skip-ad-button,.ytp-ad-skip-button-modern,.ytp-ad-skip-button');" +
                    "const canSkip=!!(skipEl&&skipEl.offsetParent!==null&&!skipEl.disabled);" +
                    "return JSON.stringify({title:(m&&m.title)||txt(p,['.title','#title'])||''," +
                    "artist:(m&&m.artist)||(txt(p,['.byline','#byline']).split('•')[0]||'').trim()," +
                    "artwork:art||(img?(img.currentSrc||img.src||''):''),playing:v?!v.paused:false," +
                    "cur:v?v.currentTime:0,dur:v&&Number.isFinite(v.duration)?v.duration:0,signedIn,shuffle,canSkip});})()");
                if (string.IsNullOrEmpty(raw) || raw == "null") return;

                var st = JsonObject.Parse(JsonValue.Parse(raw).GetString());
                var title = st.GetNamedString("title", "");
                var artist = st.GetNamedString("artist", "");
                var playing = st.GetNamedBoolean("playing", false);
                var signedIn = st.GetNamedBoolean("signedIn", false);
                var canSkip = st.GetNamedBoolean("canSkip", false);
                SkipAdBtn.Visibility = CompactSkipAdBtn.Visibility = canSkip ? Visibility.Visible : Visibility.Collapsed;
                if (signedIn != _isSignedIn)
                {
                    _isSignedIn = signedIn;
                    AccountTab.Content = signedIn ? "Cuenta" : "Acceder";
                }

                if (!string.IsNullOrWhiteSpace(title))
                {
                    FullTrackTitle.Text = CompactTrackTitle.Text = title;
                    FullTrackArtist.Text = CompactTrackArtist.Text = artist;
                    _mediaControls.DisplayUpdater.MusicProperties.Title = title;
                    _mediaControls.DisplayUpdater.MusicProperties.Artist = artist;
                    _mediaControls.DisplayUpdater.Update();
                }

                var glyph = playing ? "\uE769" : "\uE768";
                FullPlayPauseBtn.Content = CompactPlayPauseBtn.Content = glyph;
                _mediaControls.PlaybackStatus = playing ? MediaPlaybackStatus.Playing : MediaPlaybackStatus.Paused;

                var art = st.GetNamedString("artwork", "");
                if (!string.IsNullOrWhiteSpace(art) && art != _lastArtwork && Uri.TryCreate(art, UriKind.Absolute, out var uri))
                {
                    _lastArtwork = art;
                    FullCoverArt.Source = new BitmapImage(uri);
                    CompactCoverArt.Source = new BitmapImage(uri);
                    _mediaControls.DisplayUpdater.Thumbnail = Windows.Storage.Streams.RandomAccessStreamReference.CreateFromUri(uri);
                }

                if (_seekTimer?.IsEnabled != true)
                {
                    var cur = st.GetNamedNumber("cur", 0);
                    var dur = st.GetNamedNumber("dur", 0);
                    var max = Math.Max(dur, 1);
                    _updatingControls = true;
                    SeekSlider.Maximum = CompactProgressBar.Maximum = max;
                    SeekSlider.Value = CompactProgressBar.Value = Math.Min(cur, max);
                    CurrentTimeText.Text = CompactCurrentTimeText.Text = FormatTime(cur);
                    DurationText.Text = CompactDurationText.Text = FormatTime(dur);
                    _updatingControls = false;

                    // Si el modo aleatorio automático está activo y la canción está por terminar (ventana de 3s), salta a una canción aleatoria distinta a la siguiente
                    if (_isShuffleOn && playing && dur > 15 && cur >= dur - 3.0
                        && (DateTime.UtcNow - _lastAutoShuffleAt).TotalSeconds > 8)
                    {
                        _lastAutoShuffleAt = DateTime.UtcNow;
                        _ = TriggerSurpriseTrackAsync();
                    }
                }
            }
            catch
            {
            }
        }

        private void SeekSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
        {
            if (_updatingControls || _seekTimer == null) return;
            _pendingSeek = e.NewValue;
            CurrentTimeText.Text = FormatTime(e.NewValue);
            _seekTimer.Stop();
            _seekTimer.Start();
        }

        private static string FormatTime(double s)
        {
            if (double.IsNaN(s) || double.IsInfinity(s) || s < 0) s = 0;
            var t = TimeSpan.FromSeconds(s);
            return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");
        }
    }
}
