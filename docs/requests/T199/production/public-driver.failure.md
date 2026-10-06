# Public observer driver failure

On base6f8f6c65cb12288390d1ce62185b06ae46fd3ce6, public.py reached receipt construction
after the observer compilation but raised NameError: name 'free' is not defined, line35.
The intended launch-free read was missing. The frozen public invocation was not executed.
This is a producer recording-script failure, not a natural fitting or production engine result.
The original driver is preserved in Git; subsequent execution uses a corrected separate driver.
