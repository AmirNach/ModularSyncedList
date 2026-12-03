using NetCom;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ConfiglessClientManager : NetworkClientManager
{
    protected override void Awake()
    {
        base.Awake();
    }

    protected override void ApplyConfiguration(bool GotConfiguration)
    {
        //if (GotConfiguration)
        //{
            //if (!isConfigured)
            //{
                //this.ServerAddress = Config.ServerAddress;
            //}
        //}
    }
}
