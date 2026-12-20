using System;
using System.IO;
using System.Collections.Specialized;
namespace Eplan.EplApi.Base { public class Placeholder {} }
namespace Eplan.EplApi.EServices { public class Placeholder {} }
namespace Eplan.EplApi.DataModel {
 public class Pg { public object[] Functions = new object[1]; }
 public class Project { public Pg[] Pages = new[]{new Pg()}; public void Close(){} }
 public class ProjectManager { public Project OpenProject(string p){return new Project();} }
 public class PrjMessagesCollection { public PrjMessagesCollection(Project p) {} public void Clear(){} public Enumerator GetPrjMsgEnumerator(){return new Enumerator();} }
 public class Enumerator { public bool MoveNext(){return false;} public Message CurrentProjectMessage {get{return new ProjectMessage();}} }
 public class Message {public int GetGroup(){return 0;} public int GetId(){return 0;} public string GetErrorTextParameter(){return "";} public string GetAdditionalInfo(){return "";} public object GetObject1(){return null;} }
 public class ProjectMessage:Message {public string GetCategory(){return "Hint";} public string GetText(){return "";} }
}
namespace Eplan.EplApi.HEServices {
 using Eplan.EplApi.DataModel;
 public class Backup {
  public enum Type{MakeBackup}
  public enum Medium{Disk}
  public enum Amount{All}
  public void Project(string e,string t,string d,string f,Type ty,int a,Amount am,bool b,bool c,bool h,bool i){
   File.WriteAllText(Path.Combine(d,f),"MOCK BACKUP 2022+");
  }
  public void Project(string e,string t,string d,string f,Type ty,Medium m,double a,Amount am,bool b,bool c,bool h,bool i){
   File.WriteAllText(Path.Combine(d,f),"MOCK BACKUP 2.9");
  }
 }
 public class Restore {
  public static string LastTitle = "";
  public void Project(StringCollection a,string d,string t,bool u,bool q){
   LastTitle = t;
   File.WriteAllText(Path.Combine(d,"mock.elk"),"MOCK");
  }
 }
 public class Generate {public void Connections(Project p){}}
 public class Check {public void VerifyProject(Project p,string s){}}
 public class DMObjectsFinder {public DMObjectsFinder(Project p){} public object[] GetConnections(object q){return new object[1];}}
 public class Export {public enum DegreeOfColor{Color}
  public static int Mode=0;
  public void PdfProject(Project p,string a,string f,DegreeOfColor c,bool b,string l,bool z){
   if(Mode==0)File.WriteAllText(f,"%PDF-1.7 MOCK");
   else if(Mode==2)File.WriteAllText(f,"not a PDF");
  }
 }
}
class Runner {
 static int failed;
 static void Test(string root,string name,int kind){
  string box=Path.Combine(root,name); Directory.CreateDirectory(box);
  string elk=Path.Combine(box,"source.elk");File.WriteAllText(elk,"source sentinel");
  string dest=Path.Combine(box,"deliver");
  string restore=Path.Combine(box,"restore");
  string b="result.zw1",p="result.pdf",title="CLEAN_TITLE";
  string sentinel=Path.Combine(restore,"keep-this");
  if(kind==1){Directory.CreateDirectory(restore);File.WriteAllText(sentinel,"prior restore sentinel");}
  if(kind==2){Directory.CreateDirectory(dest);sentinel=Path.Combine(dest,b);File.WriteAllText(sentinel,"prior release sentinel");}
  if(kind==3)b="../outside.zw1";
  if(kind==4)restore=dest;
  if(kind==7){restore=Path.Combine(dest,"nested");}
  Eplan.EplApi.HEServices.Export.Mode=kind==5?1:kind==6?2:0;
  Eplan.EplApi.HEServices.Restore.LastTitle="";
  bool rejected=false;try{Job.Run(new[]{elk,title,dest,restore,b,p});}catch(Exception){rejected=true;}
  bool ok=kind==0 ? !rejected && File.Exists(Path.Combine(dest,p)) && File.Exists(Path.Combine(dest,b)) && Eplan.EplApi.HEServices.Restore.LastTitle==title : rejected;
  if(kind==1)ok=ok && File.Exists(sentinel) && File.ReadAllText(sentinel)=="prior restore sentinel";
  if(kind==2)ok=ok && File.Exists(sentinel) && File.ReadAllText(sentinel)=="prior release sentinel";
  if(kind==3)ok=ok && !File.Exists(Path.Combine(box,"outside.zw1"));
  if(kind==4||kind==7)ok=ok && !Directory.Exists(dest);
  Console.WriteLine((ok?"PASS ":"FAIL ")+name);
  if(!ok)failed++;
 }
 public static int Main(string[] args){
  string root=args[0];
  Test(root,"valid_new_paths_clean_title",0);
  Test(root,"existing_restore_keeps_sentinel",1);
  Test(root,"existing_delivery_keeps_sentinel",2);
  Test(root,"reject_path_traversal",3);
  Test(root,"reject_equal_folders",4);
  Test(root,"reject_missing_pdf",5);
  Test(root,"reject_wrong_pdf_header",6);
  Test(root,"reject_nested_folders",7);
  return failed==0?0:1;
 }
}
