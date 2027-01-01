using System;
using Policy=AlphaX.Hosting.AccessPolicy;
partial class Desk {
    static void TestHosting(){
        var now=new DateTime(2030,1,2,12,0,0,DateTimeKind.Utc);
        Guid owner=Guid.NewGuid(),session=Guid.NewGuid(),slot=Guid.NewGuid(),ticket=Guid.NewGuid();
        var s=new Policy.Session{owner=owner,session=session,issuer="https://identity.example",subject="owner",authenticated=true,
            issued=now.AddMinutes(-20),lastActive=now.AddMinutes(-1),stepUp=now.AddMinutes(-2)};
        var g=new Policy.Grant{owner=owner,id=slot,service="gmail",subject="first",version=1,expires=now.AddMinutes(4),canSend=true};
        string digest=new string('a',64),action="send";
        var r=new Policy.Review{owner=owner,id=ticket,session=session,grant=slot,subject="first",version=1,
            action=action,digest=digest,created=now.AddMinutes(-1),expires=now.AddMinutes(1)};
        Action<bool,string> check=(expected,label)=>{
            bool result=Policy.MayConsume(s,owner,"https://identity.example","owner",g,slot,r,ticket,action,digest,now);
            if(result!=expected)throw new Exception();
            Console.WriteLine("PASS "+label);
        };
        check(true,"Exact eligible approval");
        s.authenticated=false;check(false,"Unauthenticated");s.authenticated=true;
        s.issuer="other";check(false,"Issuer mismatch");s.issuer="https://identity.example";
        s.subject="other";check(false,"Owner subject mismatch");s.subject="owner";
        s.revoked=true;check(false,"Revoked session");s.revoked=false;
        s.lastActive=now.AddMinutes(-15);check(false,"Idle deadline");s.lastActive=now;
        s.issued=now.AddHours(-1);check(false,"Maximum session lifetime");s.issued=now.AddMinutes(-20);
        s.stepUp=now.AddMinutes(-5);check(false,"Stale step-up");s.stepUp=now;
        g.owner=Guid.NewGuid();check(false,"Another tenant grant");g.owner=owner;
        g.id=Guid.NewGuid();check(false,"Wrong selected slot");g.id=slot;
        g.version++;check(false,"Replaced grant");g.version--;
        g.subject="second";check(false,"Changed provider subject");g.subject="first";
        g.revoked=true;check(false,"Revoked permission");g.revoked=false;
        g.expires=now;check(false,"Expired grant");g.expires=now.AddMinutes(4);
        r.session=Guid.NewGuid();check(false,"Another login");r.session=session;
        r.owner=Guid.NewGuid();check(false,"Another tenant review");r.owner=owner;
        r.expires=now;check(false,"Expired approval");r.expires=now.AddMinutes(1);
        r.consumed=true;check(false,"Consumed approval");r.consumed=false;
        r.digest=new string('b',64);check(false,"Changed content");r.digest=digest;
        action="trash";check(false,"Swapped action");r.action=action;
        check(false,"Missing trash capability");g.canTrash=true;check(true,"Reviewed trash capability");
        action=r.action="delete";check(false,"Unsupported action");
        g.canPublish=true;action=r.action="publish";check(false,"Wrong service for publication");
        g.service="linkedin";check(true,"Reviewed member publication");
    }
}
