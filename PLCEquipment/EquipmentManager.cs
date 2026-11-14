using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using VerticalLiftWorker.PLCCommunication;
using VLS.PLCTags;

namespace VLS.PLCEquipment
{
    public class EquipementManager
    {
        private string GetTagAddress(string tagName)
        {
            var tag = new PlCTagList(GlobalData.ConnectionString).GetTag(tagName)
                ?? throw new InvalidOperationException($"PLC operation '{tagName}' was not found in NewPlcTags.");

            if (string.IsNullOrWhiteSpace(tag.Tag))
                throw new InvalidOperationException($"PLC operation '{tagName}' has no Tags address in NewPlcTags.");

            return tag.Tag;
        }

        public void WriteExtractorCommand(string tagName, int value) {
            PLCTags.PLCTags.WriteTag(GetTagAddress(tagName), value);
        
        }

        public int TaskStatus(string TagName)
        {
            return PLCTags.PLCTags.ReadTagInt(GetTagAddress(TagName));
        }


        public int ReadFaultRegister(string registerName)
        {
            return PLCTags.PLCTags.ReadTagInt(
                GetTagAddress(registerName)
            );
        }
    }
}