// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
internal static class HkLowerWords
{
    internal const int Unknown=0, NoMap=1, NoEntries=2, NoJournal=3, Inspect=4, Back=5, Swipe=6, Done=7, Remaining=8, Equipped=9, Cost=10;
    // New hints only: stock content, tab names, gear state and costs come from the game's sheets.
    static readonly Dictionary<string,string[]> Text=new Dictionary<string,string[]>(StringComparer.Ordinal) {
      ["KO"]=new[]{"이름 없음","이 지역의 지도를 아직 얻지 않았어요","아직 표시할 항목이 없어요","아직 기록된 몬스터가 없어요","항목을 눌러 살펴보기","돌아가기","위아래로 넘기기","기록 완료","기록까지 {0}마리","장착","비용"},
      ["EN"]=new[]{"Unknown","No map for this area","No entries yet","No journal entries yet","Tap an icon to inspect","Back","Swipe to read","Notes unlocked","{0} until notes","Equipped","Cost"},
      ["DE"]=new[]{"Unbekannt","Keine Karte für dieses Gebiet","Noch keine Einträge","Noch keine Tagebucheinträge","Zum Ansehen antippen","Zurück","Zum Lesen wischen","Eintrag vollständig","Noch {0} für den Eintrag","Ausgerüstet","Kosten"},
      ["ES"]=new[]{"Desconocido","No tienes el mapa de esta zona","Aún no hay entradas","Aún no hay entradas en el diario","Toca un icono para ver más","Volver","Desliza para leer","Notas desbloqueadas","Faltan {0} para las notas","Equipado","Coste"},
      ["FR"]=new[]{"Inconnu","Aucune carte pour cette zone","Aucune entrée","Aucune entrée dans le journal","Touchez une icône pour voir","Retour","Faites défiler pour lire","Notes débloquées","Encore {0} pour les notes","Équipé","Coût"},
      ["IT"]=new[]{"Sconosciuto","Nessuna mappa di quest’area","Nessuna voce","Nessuna voce del diario","Tocca un’icona per vedere","Indietro","Scorri per leggere","Note sbloccate","Ne mancano {0} per le note","Equipaggiato","Costo"},
      ["JA"]=new[]{"不明","このエリアの地図は未入手","まだ項目がありません","まだ記録がありません","アイコンをタッチして見る","戻る","上下にスワイプ","記録完了","記録まであと{0}体","装備中","コスト"},
      ["PT"]=new[]{"Desconhecido","Sem mapa desta área","Ainda não há entradas","Ainda não há entradas no diário","Toque num ícone para ver","Voltar","Deslize para ler","Notas desbloqueadas","Faltam {0} para as notas","Equipado","Custo"},
      ["RU"]=new[]{"Неизвестно","Нет карты этой области","Пока нет записей","Пока нет записей в журнале","Нажмите на значок","Назад","Листайте для чтения","Заметки открыты","До заметок осталось {0}","Надето","Цена"},
      ["ZH"]=new[]{"未知","尚未获得此区域的地图","暂无条目","暂无日志记录","点击图标查看","返回","上下滑动阅读","笔记已解锁","再击败{0}只即可记录","已装备","花费"},
      ["ZH_TW"]=new[]{"未知","尚未取得此區域的地圖","暫無項目","暫無日誌記錄","點擊圖示查看","返回","上下滑動閱讀","筆記已解鎖","再擊敗{0}隻即可記錄","已裝備","花費"},
    };
    static readonly string[] StockTabs={"PANE_INVENTORY","PANE_CHARMS","PANE_JOURNAL","PANE_MAP"};
    static readonly string[] EnglishTabs={"Items","Charms","Journal","Map"};
    static readonly string[] KoreanTabs={"아이템","부적","몬스터처치정보","지도"};
    internal static string Hint(string locale,int id)
        =>(Text.TryGetValue(locale??"",out var strings)?strings:Text["EN"])[id];
    internal static string Tab(string locale,int tab,Func<string,string> stock)
    {
        // Keep the four Korean labels the port already uses. Other languages
        // reuse the exact words from Hollow Knight's own inventory panes.
        if(locale=="KO")return KoreanTabs[tab];
        var v=stock?.Invoke(StockTabs[tab]);
        return string.IsNullOrWhiteSpace(v)?EnglishTabs[tab]:v.Replace("<br>"," ").Replace("\\n"," ").Trim();
    }
}
