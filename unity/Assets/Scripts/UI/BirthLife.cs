using System;
using System.Globalization;
using System.Threading.Tasks;
using UnityEngine;

namespace NoteBuddy.UnityGame
{
    public sealed partial class BirthScreen
    {
        private Rect lifeButton, lifeHint;
        private bool lifeBusy, dailyPhoto, greetingDue, lifeRefreshing;
        private string lifeMessage, diaryDay, lifePreference, greetedFor;
        private Texture2D diaryPicture;
        private float gardenReadyAt, clockRetry, snapTime, welcomeAt;
        private int journalSection;
        private Vector2 diaryScroll, journalText;
        private Task lifeQueue = Task.CompletedTask;
        private AtelierLifeState Book => record?.life;
        private bool LifePanel => adventurePanel == "life";
        private bool LifeFree => world && !lifeBusy && !villageVisitPending && !housingBusy && !IsBusy && InteractionFree;
        private int RemainingGrowth => Mathf.Max(0,Mathf.CeilToInt(gardenReadyAt-Time.realtimeSinceStartup));

        private void BindHomeLife()
        {
            world.TrailFound += (id,step) => _ = SubmitLife("find",id,step);
            world.StationRequested += ActAtStation;
            world.PhotoForDiary += jpeg => { if (!string.IsNullOrEmpty(jpeg)) _ = SubmitLife("photo",image:jpeg); };
        }

        private void InitializeLife(AtelierLifeState state)
        {
            ReleaseDiary();
            lifePreference = "atelier.life.v1."+Hash128.Compute(GameBridge.ProfileDirectory);
            world.SelfDirected = PlayerPrefs.GetInt(lifePreference+".motion",1)!=0;
            dailyPhoto = PlayerPrefs.GetInt(lifePreference+".picture",1)!=0;
            greetingDue = world.SelfDirected && greetedFor!=record.draftId;
            welcomeAt = Time.unscaledTime+5;
            snapTime = Time.unscaledTime+12;
            lifeMessage = "";
            SyncLife(state);
        }

        private void SyncLife(AtelierLifeState state,bool reward = false)
        {
            if (state == null || record == null || !world) return;
            if (record.life!=null && state.day!=record.life.day)
            {
                world.EndTrail();
                greetingDue = true;
                welcomeAt = Time.unscaledTime+3;
                snapTime = Time.unscaledTime+7;
            }
            record.life=state;
            gardenReadyAt=Time.realtimeSinceStartup+(state.garden?.waitSeconds ?? 0);
            world.SetDailySchedule(state.host,state.minute/60);
            world.ApplyGarden(state.garden);
            if (!reward) return;
            SyncWallet(state.coins);
            if (record.adventure!=null) record.adventure.residents=state.residents;
            if (record.housing!=null) record.housing.residents=state.residents;
        }

        private string FirstThought()
        {
            var care=record.care;
            if (care!=null && care.fullness<24) return GameLanguage.Text("왔구나! 같이 뭐 좀 먹을까?", "You're here! Could we share a bite?");
            if (care!=null && care.energyMax>0 && care.energy==0) return GameLanguage.Text("네 옆에서 조금만 쉬어도 될까?", "Mind if I rest next to you?");
            if (care!=null && care.bond>=65) return GameLanguage.Text("네 발소리인 줄 알았어. 보고 싶었어!", "I knew those footsteps. I missed you!");
            int hour=(Book?.minute ?? 0)/60;
            return hour<6 ? GameLanguage.Text("아직 깨어 있었네. 별을 더 볼까?", "Still awake? Let's watch the stars.") :
                hour<12 ? GameLanguage.Text("잘 잤어? 오늘은 어디부터 갈까?", "Good morning! Where shall we start?") :
                hour<18 ? GameLanguage.Text("왔구나! 같이 놀 생각하고 있었어.", "You're here! I was hoping we could play.") :
                GameLanguage.Text("오늘 하루는 어땠어? 옆에 있어 줄게.", "How was your day? I'll keep you company.");
        }

        private void UpdateLife()
        {
            if (phase!="born" || !world || record==null || !LifeFree || failure!=null || resetOpen || recoveryNotice!=null ||
                (desktop && desktop.Active) || world.PhotoActive || world.HousingEditing || villageShop) return;
            if (AdventureOpen && !LifePanel) return;
            if (Time.unscaledTime >= clockRetry && !lifeRefreshing && (LifePanel || HomeKeysAvailable))
            {
                clockRetry=Time.unscaledTime+1;
                var now=DateTime.UtcNow.AddHours(9);
                if (Book==null || Book.day!=now.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture) || Book.minute/60!=now.Hour ||
                    (Book.garden?.stage=="sprout" && RemainingGrowth<=0))
                {
                    clockRetry=Time.unscaledTime+5;
                    _ = RefreshLife();
                }
            }
            if (LifePanel)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.L)) CloseAdventure();
                return;
            }
            if (!HomeKeysAvailable || !Application.isFocused || string.IsNullOrEmpty(record.draftId) ||
                !world.CanTravel || !string.IsNullOrEmpty(Input.compositionString)) return;
            if (Input.GetKeyDown(KeyCode.L)) { OpenLife(); return; }
            if (world.OnTrail && Input.GetKeyDown(KeyCode.Escape)) { world.EndTrail(); return; }
            if (TutorialVisible || !string.IsNullOrEmpty(chatInput) || world.OnTrail || bubble.Visible || Book==null) return;
            if (greetingDue && world.SelfDirected && Time.unscaledTime>=welcomeAt)
            {
                greetingDue=false;
                greetedFor=record.draftId;
                bubble.Say(FirstThought());
            }
            if (dailyPhoto && !Book.HasSnapshot && Time.unscaledTime>=snapTime && !lifeRefreshing)
            {
                snapTime=Time.unscaledTime+90;
                var jpeg=world.DiaryThumbnail();
                if (!string.IsNullOrEmpty(jpeg)) _ = SubmitLife("photo",image:jpeg,automatic:true);
            }
        }

        private void OpenLife(int section=0)
        {
            if (!LifeFree || !world.CanTravel || (AdventureOpen && adventurePanel!="memories")) return;
            memoryBook = null;
            ShowAdventurePanel("life");
            lifeMessage="";
            // An event outside the journal may have added a newer day since the last visit.
            ReleaseDiary();
            _ = RefreshLife();
            SelectLifePage(section);
        }

        private void SelectLifePage(int section)
        {
            journalSection=section;
            journalText=diaryScroll=Vector2.zero;
            lifeMessage="";
            if (section!=2) ReleaseDiary();
            else if (!lifeRefreshing && Book?.pages?.Length>0) ShowEntry(Book.pages[0].day);
        }

        private void ReleaseDiary()
        {
            if (diaryPicture) Destroy(diaryPicture);
            diaryPicture=null;
            diaryDay=null;
        }

        private void ShowEntry(string day)
        {
            if (diaryDay==day) return;
            ReleaseDiary();
            diaryDay=day;
            journalText=Vector2.zero;
            var page=Array.Find(Book.pages,p=>p.day==day);
            if (page?.hasPhoto==true) _ = SubmitLife("page",date:day);
        }

        private async Task RefreshLife()
        {
            if (lifeRefreshing) return;
            lifeRefreshing=true;
            try { await SubmitLife("status"); }
            finally { lifeRefreshing=false; }
            if (this && LifePanel && journalSection==2 && Book?.pages?.Length>0 && diaryDay==null) ShowEntry(Book.pages[0].day);
        }

        private void ActAtStation(string place)
        {
            if (!LifeFree || !HomeKeysAvailable || Book==null || place!=world.Annex) return;
            if (place=="library") _ = SubmitLife("read");
            else if (place=="attic") _ = SubmitLife("gaze");
            else
            {
                switch(Book.garden?.stage)
                {
                    case "empty": OpenLife(4); break;
                    case "seed": _ = SubmitLife("water"); break;
                    case "ripe": _ = SubmitLife("harvest"); break;
                    case "sprout":
                        if (RemainingGrowth==0) _ = RefreshLife();
                        else bubble.Say(GameLanguage.Text($"조금만 더 기다려 줘. {RemainingGrowth}초 남았어.", $"Just {RemainingGrowth} seconds to go."));
                        break;
                    default: bubble.Say(GameLanguage.Text("내일 다시 씨를 심자!", "Let's plant another seed tomorrow!")); break;
                }
            }
        }

        // Queue only journal requests. A background photo cannot race a harvest for the same revision.
        private Task SubmitLife(string action,string theme=null,int step=0,string crop=null,string image=null,
            bool automatic=false,string date=null)
        {
            var req=Interaction("life");
            req.action=action;
            req.themeId=theme;
            req.step=step;
            req.cropId=crop;
            req.image=image;
            req.automatic=automatic;
            req.day=date ?? Book?.day;
            bool visible=action!="status" && action!="page" && action!="photo";
            if (visible && lifeBusy) return Task.CompletedTask;
            if (visible) lifeBusy=true;
            return lifeQueue=RunLife(lifeQueue,record,req,visible);
        }

        private async Task RunLife(Task previous,GameReply owner,GameRequest request,bool visible)
        {
            string act=request.action;
            try
            {
                await previous;
                if (!this || record!=owner || !world || phase!="born") return;
                if (act=="page" && (request.day!=diaryDay || !LifePanel)) return;
                request.revision=Book?.revision ?? 0;
                var reply=await GameBridge.CallAsync(request);
                if (!this || record!=owner || !world || phase!="born") return;
                if (!reply.ok || reply.life==null) throw new InvalidOperationException(reply.error);
                if (act=="page")
                {
                    if (LifePanel && request.day==diaryDay && !string.IsNullOrEmpty(reply.image))
                    {
                        var photo = new Texture2D(2,2,TextureFormat.RGB24,false);
                        try
                        {
                            if (photo.LoadImage(Convert.FromBase64String(reply.image),true))
                            {
                                if (diaryPicture) Destroy(diaryPicture);
                                diaryPicture=photo;
                                photo=null;
                            }
                        }
                        finally { if (photo) Destroy(photo); }
                    }
                    return;
                }
                SyncLife(reply.life,visible && reply.accepted);
                if (act=="status" || act=="photo") return;
                if (act=="find") world.ResolveFind(request.themeId,request.step,reply.accepted);
                if (!reply.accepted) { LifeFeedback(reply.line); return; }
                if (reply.awardedCoins>0) world.ShowCoinReward();
                if (act=="find" && request.step<3) return;
                if (act=="sow" && LifePanel) CloseAdventure();
                if (act!="festival" && act!="find") world.EnjoyLife(act);
                string line=act switch {
                    "sow" => GameLanguage.Text("흙을 살포시 덮었어. 이제 물을 주자!", "Tucked in! Time to water the seeds."),
                    "water" => GameLanguage.Text("새싹이 나왔어. 45초 뒤에 보자!", "A sprout! Let's check back in 45 seconds."),
                    "harvest" => GameLanguage.Text("우리가 직접 키웠어!", "We grew this together!"),
                    "read" => GameLanguage.Text("마지막 장에 작은 편지가 있었어.", "There was a little letter on the last page."),
                    "gaze" => GameLanguage.Text("도장을 모으면 별이 금빛으로 빛나!", "Each stamp lights up a golden star!"),
                    "festival" => GameLanguage.Text("축제를 도왔어요. 호감도 +2", "Festival complete. Friendship +2"),
                    _ => GameLanguage.Text("오늘의 도장을 찍었어!", "A stamp for today's page!")
                };
                if (reply.awardedCoins>0) line+=GameLanguage.Text($"  ·  +{reply.awardedCoins} 코인", $"  ·  +{reply.awardedCoins} coins");
                LifeFeedback(line);
            }
            catch (Exception e)
            {
                if (this && record==owner && world)
                {
                    if (act=="find") world.ResolveFind(request.themeId,request.step,false);
                    if (visible || LifePanel) LifeFeedback(GameLanguage.Text("생활 수첩을 다시 열어 확인해 주세요.", "Please reopen the daily journal to check."));
                    Debug.LogWarning("Life journal "+act+" · "+e.Message);
                }
            }
            finally { if (visible) lifeBusy=false; }
        }

        private void LifeFeedback(string message)
        {
            lifeMessage=message;
            if (!LifePanel && bubble && !settingsOpen) bubble.Say(message);
        }
    }
}
