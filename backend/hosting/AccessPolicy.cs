using System;

namespace AlphaX.Hosting {
    // Pass authenticated middleware results and database records only, never a posted object.
    public static class AccessPolicy {
        public sealed class Session {
            public Guid owner, session;
            public string issuer,subject;
            public DateTime issued,lastActive,stepUp;
            public bool authenticated,revoked;
        }
        public sealed class Grant {
            public Guid owner, id;
            public string service,subject;
            public long version;
            public DateTime expires;
            public bool revoked,canSend,canTrash,canPublish;
        }
        public sealed class Review {
            public Guid owner,session,grant,id;
            public long version;
            public DateTime created,expires;
            public string action,digest,subject;
            public bool consumed;
        }
        public static bool SignedIn(Session s,Guid owner,string issuer,string subject,DateTime now){
            return s!=null&&owner!=Guid.Empty&&s.owner==owner&&s.session!=Guid.Empty&&
                s.authenticated&&!s.revoked&&!String.IsNullOrWhiteSpace(issuer)&&!String.IsNullOrWhiteSpace(subject)&&
                s.issuer==issuer&&s.subject==subject&&now.Kind==DateTimeKind.Utc&&
                s.issued.Kind==DateTimeKind.Utc&&s.lastActive.Kind==DateTimeKind.Utc&&
                s.issued<=s.lastActive&&s.lastActive<=now&&now-s.issued<TimeSpan.FromHours(1)&&
                now-s.lastActive<TimeSpan.FromMinutes(15);
        }
        // Precondition for transactional consumption only. No state or transport lives here.
        public static bool MayConsume(Session s,Guid owner,string issuer,string subject,Grant g,Guid selected,
            Review r,Guid requested,string action,string computedDigest,DateTime now){
            if(!SignedIn(s,owner,issuer,subject,now)||g==null||r==null||
                s.stepUp.Kind!=DateTimeKind.Utc||s.stepUp<s.issued||s.stepUp>now||now-s.stepUp>=TimeSpan.FromMinutes(5)||
                g.owner!=owner||g.revoked||g.expires.Kind!=DateTimeKind.Utc||g.expires<=now||
                g.id==Guid.Empty||g.id!=selected||g.version<1||String.IsNullOrWhiteSpace(g.subject)||
                r.id==Guid.Empty||r.id!=requested||r.consumed||r.owner!=owner||r.session!=s.session||
                r.grant!=g.id||r.version!=g.version||r.subject!=g.subject||r.action!=action||
                r.created.Kind!=DateTimeKind.Utc||r.expires.Kind!=DateTimeKind.Utc||
                r.created<s.issued||r.created>now||r.expires<=now||r.expires-r.created>TimeSpan.FromMinutes(2)||
                String.IsNullOrEmpty(computedDigest)||computedDigest.Length!=64||computedDigest!=r.digest)return false;
            switch(action){
                case "send":return g.service=="gmail"&&g.canSend;
                case "trash":case "restore":return g.service=="gmail"&&g.canTrash;
                case "publish":return g.service=="linkedin"&&g.canPublish;
                default:return false;
            }
        }
    }
}
