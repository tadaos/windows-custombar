using System;
using System.IO;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Media;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

partial class Bar {
    DateTimeOffset seen;
    bool checking;
    void NotificationOption(){
        var opt=new CheckBox{Style=(System.Windows.Style)w.FindResource(typeof(CheckBox)),Content="Avisos de apps · somente nomes",Foreground=Brushes.White,IsChecked=hidden.Contains("NotifyAppsOn"),Margin=new System.Windows.Thickness(0,5,0,8)};
        body.Children.Add(opt);
        opt.Click+=async delegate{
            bool enabled=opt.IsChecked==true;
            opt.IsEnabled=false;
            try{
                if(enabled){
                    var access=await UserNotificationListener.Current.RequestAccessAsync();
                    if(access!=UserNotificationListenerAccessStatus.Allowed)throw new UnauthorizedAccessException();
                    seen=DateTimeOffset.UtcNow;
                    hidden.Add("NotifyAppsOn");
                }else hidden.Remove("NotifyAppsOn");
                File.WriteAllLines(path,hidden);
            }catch(Exception){
                opt.IsChecked=false;hidden.Remove("NotifyAppsOn");
                System.Windows.MessageBox.Show("O Windows não liberou os avisos de aplicativos. Os outros eventos da ilha continuam disponíveis.","Dynamic Island");
            }finally{opt.IsEnabled=true;}
        };
    }
    async void Notifications(){
        if(!hidden.Contains("NotifyAppsOn")||checking)return;
        checking=true;
        try{
            var listener=UserNotificationListener.Current;
            if(listener.GetAccessStatus()!=UserNotificationListenerAccessStatus.Allowed){hidden.Remove("NotifyAppsOn");return;}
            var alerts=await listener.GetNotificationsAsync(NotificationKinds.Toast);
            var last=alerts.Where(a=>a.CreationTime>seen).OrderByDescending(a=>a.CreationTime).FirstOrDefault();
            if(last!=null && ready && hidden.Contains("NotifyAppsOn")){
                seen=last.CreationTime;
                Notice("\uEA42",last.AppInfo.DisplayInfo.DisplayName,"Nova notificação");
            }
        }catch(Exception){hidden.Remove("NotifyAppsOn");}
        finally{checking=false;}
    }
}
